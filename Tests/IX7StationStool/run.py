"""Replay a station's standing lift followed by the real hand draw at a tall recipe bench."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
shared = here.parent / "DailyHands"
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

long_hands = "--long-hands" in sys.argv[2:]

with TemporaryDirectory(prefix="station-stool-") as temp:
    out = Path(temp)
    subprocess.run([sys.executable, shared / "compile.py", repo, out], check=True)
    daily = (repo / "Source/DailyHands.cs").read_text()
    members = [block(daily, signature) for signature in (
        "static void DrawStool(", "static bool AtRecipeStool(", "static void AnchorStoolDrawOrigin(",
        "internal static float StationLift(", "internal static Act Select(", "static Act SelectToil(")]
    (out / "Station.cs").write_text("namespace Fixture;\nstatic partial class DailyHands {\n" +
        "\n".join(members) + "\n}\n")
    for name in ("Fixture.cs", "HandDrawFixture.cs", "test.csproj"):
        shutil.copy(shared / name, out)
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here / ("LongHands.cs" if long_hands else "Program.cs"), out / "Program.cs")
    flags = "STATION_STOOL"
    if long_hands:
        clock = (repo / "Source/BodyPartMotion.Clock.cs").read_text()
        (out / "Clock.cs").write_text("namespace Fixture;\n" + clock[clock.index("static partial class BodyPartMotion"):])
        flags += "%3BHAND_GAME_CLOCK"
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp,
        f"-p:DefineConstants={flags}", "-p:NuGetAudit=false"]).returncode)
