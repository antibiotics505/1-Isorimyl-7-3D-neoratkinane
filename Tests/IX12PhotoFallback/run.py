"""Replay native directory selection with a real recorded clip and the selected live provider."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
src = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1])/"Source"
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent/"EmoteEpisodes"))
from run import block

with TemporaryDirectory(prefix="native-portrait-") as temp:
    root = Path(temp)
    for name in ["SettingsBook.cs", "BookActorSlot.cs", "PhotoPlayer.cs", "PreviewFilm.cs", "PhotoPlane.cs"]:
        shutil.copy(src/name,root)
    actor = (src/"SettingsActor.cs").read_text()
    start = actor.index("namespace RatkinFacePlaybackTest;")
    stop = actor.index("// Consume the loaded race definition")
    (root/"Source.cs").write_text("using SettingsPresentation;\nusing UnityEngine;\nusing V4=System.Numerics.Vector4;\n"+actor[start:stop])
    view = (src/"BookView.cs").read_text()
    methods = ["void Pick(", "void SetFilm(", "public bool SelectFromDirectory("]
    native = (src/"RatkinRenderSettings.cs").read_text()
    # Bind the page's actual motion toggle, recorded clip and live selection mapping.
    helpers = native[native.index("    SettingRow Toggle("):native.index("    var jellyOff=")]
    row = next(line.strip().rstrip(",") for line in native.splitlines() if 'Toggle("dailyHandActions"' in line)
    card = view[view.index("        bool live=liveActor?.Active==true;"):view.index("        float fraction=photoFold")]
    paint = view[view.index("                    if(live){",view.index("if(live||player.Texture!=null)")):view.index("                }finally{Widgets.EndGroup();}")]
    (root/"View.cs").write_text("using UnityEngine;\nusing RatkinFacePlaybackTest;\nnamespace SettingsPresentation;\n"
        +"partial class BookView {\n"+"\n".join(block(view, method) for method in methods)
        +"\ninternal SettingRow ConfigureRow(RatkinRenderSettings p){\n"+helpers+"\nreturn "+row+";\n}\n"
        +"internal bool DrawPhoto(){bool hasPreview=Selected?.Preview!=null,repaint=true;float now=Time.realtimeSinceStartup;\n"
        +card+"\nif(!showPhoto)return false;var aperture=new Rect(0,0,24,16);\n"+paint+"\nreturn true;\n}}")
    for name in ["Host.cs","Program.cs"]:
        shutil.copy(here/name,root)
    shutil.copy(here.parent/"DailyHands/test.csproj",root)
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",root,"-p:NuGetAudit=false"]).returncode)
