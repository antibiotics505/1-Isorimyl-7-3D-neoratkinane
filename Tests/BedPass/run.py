"""Execute the bed figure pass and its placement consumers with deterministic host geometry."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
bed = (repo / "Source/BedRest.cs").read_text()
playback = (repo / "Source/Playback.cs").read_text()

def part(source, start, stop):
    p = source.index(start)
    return source[p:source.index(stop, p)]

members = [
    part(bed, " sealed class Rest", " // Keep the native"),
    part(bed, " static void AlignBlanket(", " internal static void Init("),
    part(bed, " internal static void PrepareFigure(", " // Only the upper body"),
    part(bed, " internal static Matrix4x4 FigureRoot(", " static bool ShowBody("),
    bed[bed.index(" static Matrix4x4 BedRotation("):bed.rindex("}")],
]
# Include the actual pre-eligibility calls and guard, followed by the figure's bed preparation.
signature = "static bool Draw" if "static bool Draw(FigureFrame f)" in playback else "static void Draw"
entry = part(playback, signature + "(FigureFrame f)", "  try{")
end = "\nreturn replacedBody;" if signature == "static bool Draw" else ""
prepare = next(line for line in playback.splitlines() if "BedRest.PrepareFigure(f," in line)
with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    (tmp / "Bed.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class BedRest {\n"
                                 + "\n".join(members) + "\n}")
    (tmp / "Draw.cs").write_text("static partial class PlaybackMod {\n public " + entry + prepare + end + "\n}}")
    for name in ("Program.cs", "Host.cs"):
        shutil.copyfile(here / name, tmp / name)
    shutil.copyfile(here.parent / "DailyHands/test.csproj", tmp / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp]).returncode)
