"""Replay the HAR ear workers and the map figure's ownership decision."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
source = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]) / "Source"
playback = (source / "Playback.cs").read_text()
start = playback.index("   EarSides earSides=EarSides.None;")
end = playback.index("   var face=", start)
claim = next(line for line in playback.splitlines() if "f.Hide(FigureParts.Head|" in line)

with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    for name in ("EarSourceVisibility.cs", "EarVisibilityPolicy.cs"):
        shutil.copyfile(source / name, tmp / name)
    (tmp / "Draw.cs").write_text("using IsoRim;\nnamespace RatkinFacePlaybackTest;\n"
        "static class PlaybackMod { public static void Draw(FigureFrame f){\n" +
        playback[start:end] + claim + "\n}}\n")
    for name in ("Program.cs", "Host.cs"):
        shutil.copyfile(here / name, tmp / name)
    shutil.copyfile(here.parent / "DailyHands/test.csproj", tmp / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp]).returncode)
