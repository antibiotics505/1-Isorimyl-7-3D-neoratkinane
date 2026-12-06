"""Drive equipped surface submissions and the two simulation callbacks on the supplied public source."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
src = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]) / "Source"

def method(source, signature):
    start = source.index(signature)
    end = source.index("{", start) + 1
    depth = 1
    while depth:
        depth += (source[end] == "{") - (source[end] == "}")
        end += 1
    return source[start:end]

gear = (src / "WeaponEquipment59.cs").read_text()
fx = (src / "WeaponCombatEffects59.cs").read_text()
projectiles = (src / "WeaponProjectiles59.cs").read_text()
motion = (src / "WeaponCombatMotion59.cs").read_text()
owns = motion[motion.index(" static bool OwnsCombatBody("):motion.index(" static void InitCombatCompatibility(")]
scope = src / "WeaponFigurePass59.cs"
presentations = src / "WeaponPresentation59.cs"
flags = []
methods = method(gear," static EquipmentVisualPart Draw(") + method(fx," static bool CombatFlashPrefix(")
methods += method(gear," public static bool TrySocketDrawingWorld(")
methods += method(projectiles," static FlightPart BindProjectile(") + method(projectiles," static void ProjectileLaunched(") + owns
if (src / "WeaponPlacement59.cs").exists():
    placement=(src / "WeaponPlacement59.cs").read_text()
    methods+=placement[placement.index(" partial struct EquipmentFigurePass"):placement.index(" static State PlaceSample(")]
    flags.append("PLACEMENT")
if scope.exists():
    body = scope.read_text()
    methods += body[body.index(" partial struct EquipmentFigurePass"):body.index(" static bool InstallFigurePass(")]
    flags.append("FIGURE_PASS")
if presentations.exists():
    methods += presentations.read_text().split("public static partial class WeaponEquipment59 {",1)[1].rsplit("}",1)[0]
    flags.append("PRESENTATION")
if "static readonly ConditionalWeakTable<Projectile,object> nativeLaunches=" in projectiles:
    fields = projectiles.index(" static readonly ConditionalWeakTable<Projectile,object> nativeLaunches=")
    end = projectiles.index(" static readonly AccessTools.FieldRef<Projectile,Thing>",fields)
    methods += projectiles[fields:end]
launch = "--launch" in sys.argv[2:]
if launch:
    scope_start = gear.index(" static bool InScope(")
    methods += gear[scope_start:gear.index(";", scope_start)+1]
    methods += method(projectiles," static bool ProjectileDrawPrefix(")
    flags.append("LAUNCH")
with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    (out / "Production.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class WeaponEquipment59 {\n"+methods+"\n}")
    shutil.copyfile(here/"Host.cs",out/"Host.cs")
    shutil.copyfile(here/("LaunchProgram.cs" if launch else "Program.cs"),out/"Program.cs")
    if launch:
        shutil.copyfile(here/"LaunchHost.cs",out/"LaunchHost.cs")
    shutil.copyfile(here.parent/"DailyHands/test.csproj",out/"Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",tmp,
                             "-p:NuGetAudit=false","-p:DefineConstants="+"%3B".join(flags)]).returncode)
