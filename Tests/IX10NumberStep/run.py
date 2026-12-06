"""Drive the selected native book's step buttons and Apply footer against its settings model."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here.parents[1]
src = repo / "Source"
view = (src / "BookView.cs").read_text(encoding="utf-8")
start = view.index("case ControlKind.Step:",view.index("void Controls(SettingRow row"))
# The actual two button calls, their enable gates, and the display formatting.
controls = view[view.index("\n",start):view.index("            break;",start)]
footer = next(line for line in view.splitlines() if "if(Button(apply,8001," in line)
with TemporaryDirectory(prefix="ix10-number-") as temp:
    work = Path(temp)
    shutil.copyfile(src / "SettingsBook.cs",work / "SettingsBook.cs")
    for name in ("Host.cs","Program.cs","Replay.csproj"):
        shutil.copyfile(here/name,work/name)
    (work/"Controls.cs").write_text("namespace SettingsPresentation;\npartial class BookHost {\n"
        "void Controls(SettingRow row,Rect r,float now){float v=draft.Get(row.Id);\n"+controls+"\n}"
        "\nvoid Footer(float now){var apply=new Rect();"+footer+"\n}}",encoding="utf-8")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",work,
                             "-p:NuGetAudit=false","--",*sys.argv[2:]]).returncode)
