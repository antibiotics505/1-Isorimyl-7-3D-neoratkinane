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
    for name in ("Host.cs","Replay.csproj"):
        shutil.copyfile(here/name,work/name)
    if "--precision" in sys.argv[2:] or "--editor" in sys.argv[2:]:
        shutil.copyfile(here/"Precision.cs",work/"Program.cs")
        finish = view[view.index("    void FinishNumber(bool commit)"):view.index("    void NumberInputBoundary()")]
        shutil.copyfile(here/"EditorEvents.cs",work/"EditorEvents.cs")
        def section(start,stop):
            pos = view.index(start)
            return view[pos:view.index(stop,pos+len(start))]
        # Keep production input handling, focus, selection and summary. Skip paint and skin setup.
        field = "void NumberField(Rect r,SettingRow row,float value){if(numberRow==null){\n"
        field += section("            if(!Hit(r,7102))","        if(numberStyle==null)")
        field += "        var entry=r;\n"+section("        GUI.SetNextControlName(NumberControl);","    void SetFilm(float now)")
        dialog = section("    bool Hit(Rect r","\n    }")+"\n    }\n"
        dialog += section("    void FinishNumber(bool commit)","    void NumberField(Rect")
        dialog += field + section("    string SummaryValue(","    void RoundPaper(")
        (work/"Dialog.cs").write_text("namespace SettingsPresentation;\nusing Vector2=Vec;\n"
                                     +"partial class EditorDialog {\n"+dialog+"\n}", encoding="utf-8")
        settings = (src/"RatkinRenderSettings.cs").read_text(encoding="utf-8")
        row_start = settings.index("    var intensity=new SettingRow(")
        row_end = settings.index(";",row_start)+1
        sanitize = next(line for line in settings.splitlines() if "static float SanitizeJellyIntensity(" in line)
        (work/"RealRow.cs").write_text("namespace SettingsPresentation;\n"
            +"partial class RatkinRenderSettings {\n"+sanitize+"\n}\n"
            +"partial class BookHost {internal static SettingRow Intensity(RatkinRenderSettings p){"
            +"static string T(string label)=>label;\n"+settings[row_start:row_end]+"\nreturn intensity;}\n"+finish+"}",
            encoding="utf-8")
    else:
        shutil.copyfile(here/"Program.cs",work/"Program.cs")
    (work/"Controls.cs").write_text("namespace SettingsPresentation;\npartial class BookHost {\n"
        "void Controls(SettingRow row,Rect r,float now){float v=draft.Get(row.Id);\n"+controls+"\n}"
        "\nvoid Footer(float now){var apply=new Rect();"+footer+"\n}}",encoding="utf-8")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",work,
                             "-p:NuGetAudit=false","--",*sys.argv[2:]]).returncode)
