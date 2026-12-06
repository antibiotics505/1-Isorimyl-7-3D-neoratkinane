"""Run the complete cargo grip and anchor implementation using a late-bound host graphic."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve()
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

with TemporaryDirectory(prefix="cargo-graphics-") as temp:
    out = Path(temp)
    shared = (here.parent / "DailyHands/Fixture.cs").read_text(encoding="utf-8")
    # The shared fixture's identity transform is sufficient for a stationary hauler.
    types = [block(shared, prefix) for prefix in (
        "struct Vector3(", "struct Quaternion {", "struct Matrix4x4 {", "static class Mathf {",
        "partial class HandPlacement {", "readonly record struct IntVec3(")]
    (out / "Math.cs").write_text("global using Fixture;\nnamespace Fixture;\n" +
        "\n".join(types), encoding="utf-8")
    shutil.copyfile(repo / "Source/CarryWearHands.cs", out / "CarryWearHands.cs")
    if sys.argv[2:] == ["--reach"]:
        equipment = (repo / "Source/EquipmentHands.cs").read_text(encoding="utf-8")
        definitions = equipment[equipment.index("public readonly record struct EquipmentGrip("):]
        (out / "Equipment.cs").write_text(
            "global using static RatkinFacePlaybackTest.EquipmentTypes;\nnamespace RatkinFacePlaybackTest;\n"
            "static class EquipmentTypes {\n" + definitions + "\n}", encoding="utf-8")
        shutil.copy(here / "ReachProgram.cs", out / "Program.cs")
    else:
        shutil.copy(here / "Program.cs", out)
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here.parent / "EmoteEpisodes/Regression.csproj", out)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(out)]).returncode)
