"""Run the normal gait-to-hand sampler at identical relative times."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
src = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]) / "Source"
with TemporaryDirectory(prefix="ix11-gait-") as temp:
    out = Path(temp)
    for name in ("BodyPartMotion.Clock.cs", "HandMotion.cs"):
        shutil.copy(src/name,out)
    fit = (src/"HandPlacement.cs").read_text(encoding="utf-8")
    result = fit[fit.index(" public sealed record Result("):fit.index(" public static int Builds,")]
    (out/"Fit.cs").write_text("using UnityEngine;\nnamespace RatkinFacePlaybackTest;\nstatic class HandPlacement {\n"+result+"}\n",encoding="utf-8")
    shutil.copy(here/"Host.cs",out)
    program = "GapProgram.cs" if "--gap" in sys.argv[2:] else "Program.cs"
    shutil.copy(here/program,out/"Program.cs")
    shutil.copy(here.parent/"DailyHands/test.csproj",out)
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",temp,"-p:NuGetAudit=false"]).returncode)
