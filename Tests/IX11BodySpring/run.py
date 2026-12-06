"""Drive the selected live figure's body springs at ordinary and long-save times."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here.parents[1]
src = repo/"Source"
with TemporaryDirectory(prefix="ix11-spring-") as folder:
    out = Path(folder)
    production = (src/"BreastMotion54.cs").read_text(encoding="utf-8")
    # Keep the entire live Begin/Left path. The graphics API and material bindings start at Body.
    (out/"Live.cs").write_text(production[:production.index(" static bool Body(Part p)")]+"}\n",encoding="utf-8")
    for file in ("BodyPartMotion.Clock.cs", "BreastSpring54.cs"):
        shutil.copy(src/file,out)
    for file in ("Host.cs","Program.cs"):
        shutil.copy(here/file,out)
    shutil.copy(here.parent/"DailyHands/test.csproj",out)
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",out,"-p:NuGetAudit=false"]).returncode)
