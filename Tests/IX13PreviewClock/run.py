"""Replay the settings portrait's own elapsed clock, capture and idle pose."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
src = Path(sys.argv[1]).resolve() / "Source"
shared = Path(sys.argv[2]).resolve() / "SharedCore/Source"
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

with TemporaryDirectory(prefix="portrait-clock-") as folder:
    dest = Path(folder)
    for source in (src / "ElasticIdle52.cs", shared / "IdleMotion.cs", here / "Host.cs",
                   here / "Program.cs", here.parent / "DailyHands/test.csproj"):
        shutil.copy(source, dest)
    contract = (shared / "BehaviorContractsV1.cs").read_text(encoding="utf-8")
    (dest / "Api.cs").write_text("namespace SharedFigureRuntime.Contracts;\n"
        + block(contract, "public sealed class IdleMotionV1 {"), encoding="utf-8")
    actor = (src / "SettingsActor.cs").read_text(encoding="utf-8")
    actor = actor[actor.index("internal sealed class SettingsActor :"):]
    # Leave the dynamic camera and submitted textures to the host; the game owns
    # the elapsed clock, the sampling call and the argument actually sent to Draw.
    methods = [block(actor, m) for m in ("void Advance()", "public void DrawPlate(",
                                          "bool CaptureSubject(")]
    (dest / "Actor.cs").write_text("partial class SettingsActor {\n" + "\n".join(methods) + "\n}")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", dest,
                             "-p:NuGetAudit=false"]).returncode)
