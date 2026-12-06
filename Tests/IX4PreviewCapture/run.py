"""Exercise the Ratkin portrait adapter against the selected shared V1 implementation."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
engine, ratkin = (Path(path).resolve() for path in sys.argv[1:3])
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

with tempfile.TemporaryDirectory() as directory:
    out = Path(directory)
    shared = engine / "SharedCore/Source"
    api = (shared / "ConsumerContractsV1.cs").read_text(encoding="utf-8")
    owner = (ratkin / "Source/PreviewPawnOwner.cs").read_text(encoding="utf-8")
    usings = "using Waylith.Rendering;\nusing Verse;\n"
    (out / "Contract.cs").write_text(usings + "namespace SharedFigureRuntime.Contracts;\n" +
        block(api, "public sealed class PreviewCaptureV1"), encoding="utf-8")
    (out / "Adapter.cs").write_text(usings + "using SharedFigureRuntime.Contracts;\n" +
        block(owner, "namespace SettingsPresentation {"), encoding="utf-8")
    shutil.copyfile(shared / "PawnCommandCapture.cs", out / "PawnCommandCapture.cs")
    shutil.copyfile(here / "Program.cs", out / "Program.cs")
    shutil.copyfile(here.parent / "DailyHands/test.csproj", out / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", out]).returncode)
