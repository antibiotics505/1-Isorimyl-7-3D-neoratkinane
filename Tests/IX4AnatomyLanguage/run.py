"""Run the supported and unlabeled health-record language controls against a selected source tree."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
source = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    shutil.copyfile(source / "Source/UnsupportedParts.cs", tmp / "UnsupportedParts.cs")
    shutil.copyfile(here.parent / "AnatomyVisibility/Host.cs", tmp / "Host.cs")
    shutil.copyfile(here / "Program.cs", tmp / "Program.cs")
    shutil.copyfile(here.parent / "DailyHands/test.csproj", tmp / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp]).returncode)
