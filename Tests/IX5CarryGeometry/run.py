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
    for file in ("Host.cs", "Program.cs"):
        shutil.copy(here / file, out)
    shutil.copy(here.parent / "EmoteEpisodes/Regression.csproj", out)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(out)]).returncode)
