"""Exercise the checked-out optional bubble/label hooks against real CLR layout metadata."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
source = (repo / "Source/EmoteComposite.cs").read_text(encoding="utf-8")

def member(prefix):
    start = source.index("    static " + prefix)
    end = source.index("\n    }", source.index("{", start)) + len("\n    }")
    return source[start:end]

hooks = [member("void InstallExternalBubbleLayout"),
         member("IEnumerable<CodeInstruction> AdjustExternalBubbleRect"),
         member("IEnumerable<CodeInstruction> AdjustIsoNameplateRect")]
if "static LocalVariableInfo UniqueRect(" in source:
    hooks.append(member("LocalVariableInfo UniqueRect("))
with TemporaryDirectory(prefix="ratkin-optional-overlay-") as temp:
    out = Path(temp)
    (out / "Hooks.cs").write_text("using System.Reflection;\nusing System.Reflection.Emit;\n"
        + "static partial class EmoteComposite {\n" + "\n".join(hooks) + "\n}", encoding="utf-8")
    shutil.copyfile(here / "Program.cs", out / "Program.cs")
    (out / "Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        '<TargetFramework>net9.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Optimize>false</Optimize>'
        '<NoWarn>CS0649</NoWarn></PropertyGroup></Project>', encoding="utf-8")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp]).returncode)
