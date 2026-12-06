"""Exercise production cast-to-reload hand arbitration with the shared daily-hand host fixture."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
daily_fixture = here.parent / "DailyHands"
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parent.parent
src = repo / "Source"


def between(text, start, stop):
    first = text.index(start)
    return text[first:text.index(stop, first + len(start))]


daily = (src / "DailyHands.cs").read_text()
reload = (src / "WeaponReload59.cs").read_text()
animation = (src / "WeaponSpecialAnimations59.cs").read_text()
# The public records refer to game-owned types. Nest them in an internal fixture
# container so they can be compiled against internal replacements for those types.
declarations = between(reload, "public enum WeaponReloadPhase59", " internal static void Init(Harmony harmony)")
handlers = (between(daily, " static void Dosed(", " static void BeatFire") +
            between(daily, " internal static Act Select(", " internal static int StyleFor("))
phase_and_owner = between(reload, " static bool ReloadPhase(", " static void InitReloadVisual(")
binding = between(animation, '  pose.Parts["round"].Visible=false;', "  if(pose.State!=WeaponState59.Combat)")
generated = f"""using System.Runtime.CompilerServices;
using static Fixture.ReloadTypes;
namespace Fixture;
static class ReloadTypes {{
{declarations}
}}
}}
static partial class DailyHands {{
{handlers}
}}
static partial class WeaponEquipment59 {{
{phase_and_owner}
}}
static partial class ReloadAttachment {{
    internal static void Bind(WeaponEquipment59.WeaponPose pose) {{
{binding}
    }}
}}
"""

with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    subprocess.run([sys.executable, str(daily_fixture / "compile.py"), str(repo), tmp], check=True)
    for name in ("Fixture.cs", "HandDrawFixture.cs", "test.csproj"):
        shutil.copy(daily_fixture / name, out)
    for name in ("ExtraHost.cs", "Program.cs"):
        shutil.copy(here / name, out)
    (out / "Reload.production.cs").write_text(generated)
    command = [os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp,
               "-p:NuGetAudit=false", "-p:DefineConstants=RELOAD_HANDOFF"]
    sys.exit(subprocess.run(command).returncode)
