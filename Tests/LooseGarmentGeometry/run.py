"""Exercise the loose item's registration, saved dimensions, ground submission and carry contacts."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
code = (repo / "Source/LooseApparel59.cs").read_text(encoding="utf-8")
# Omit only Harmony installation, the carrier's native position hook and the
# unrelated triangle query/diagnostic. The blocks surrounding these are verbatim.
def span(start, stop):
    return code[code.index(start):code.index(stop)]
source = (code[:code.index(" public static void Init(")]
          + span(" public static void Remember(", " static bool CarriedPrefix(")
          + span(" public static bool Draw(Thing", " // Find a point on the real lower")
          + span(" public static bool CarryGeometry(", " public static object Snapshot(") + "}\n")
with tempfile.TemporaryDirectory(prefix="loose-geometry-") as temporary:
    target = Path(temporary)
    (target / "Loose.cs").write_text(source, encoding="utf-8")
    (target / "Proof.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
        '<OutputType>Exe</OutputType><TargetFramework>net9.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>'
        '</PropertyGroup></Project>', encoding="utf-8")
    for filename in ("Host.cs", "Program.cs"):
        shutil.copyfile(here / filename, target / filename)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temporary]).returncode)
