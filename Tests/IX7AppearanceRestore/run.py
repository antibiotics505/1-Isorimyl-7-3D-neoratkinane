"""Replay saved appearance restoration and first world-pawn save through the component callbacks."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
src = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]) / "Source"
profile = (src / "BodyProfile53.cs").read_text()


def before(first, last):
    start = profile.index(first)
    return profile[start:profile.index(last, start)]


with tempfile.TemporaryDirectory(prefix="appearance-restore-") as temp:
    out = Path(temp)
    for name in ("Appearance54.cs", "SkinPalette.cs"):
        shutil.copy(src / name, out)
    parts = [before(" public static readonly bool Requested", " public static void Init("),
             before(" public static bool IsRace(", "\n"),
             before(" public static void ResetCache(", " public static bool OriginalSizeForReview")]
    (out / "Profile.cs").write_text("using System.Runtime.CompilerServices;\nnamespace RatkinFacePlaybackTest;\n"
                                    "static partial class BodyProfile53 {\n" + "\n".join(parts) + "\n}\n")
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here / "Program.cs", out)
    shutil.copy(here.parent / "DailyHands/test.csproj", out)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp,
                             "-p:NuGetAudit=false"]).returncode)
