"""Replay the production recoil solver and hand-release interpolation across nested views."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
src = repo / "Source"
combat = (src / "WeaponCombatMotion59.cs").read_text()


def between(source, start, stop):
    offset = source.index(start)
    return source[offset:source.index(stop, offset + len(start))]


with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    scope = src / "WeaponFigurePass59.cs"
    context = between(scope.read_text(), " partial struct EquipmentFigurePass", " static bool InstallFigurePass(") if scope.exists() else ""
    has_motion_scope = " static CombatMotion FigureMotion(" in combat
    history = " partial struct EquipmentFigurePass" if has_motion_scope else " static CombatMotion CombatFor("
    parts = [
        context,
        between(combat, " sealed class CombatMotion {", " // Shared resolution"),
        between(combat, history, " // Applied before"),
        between(combat, " public static Matrix4x4 CombatBodyRoot(", " static void CombatWeaponPose("),
        between(combat, " internal static void CombatFreeHands(", " public static Thing CombatHandWeapon("),
    ]
    clock = (src / "BodyPartMotion.Clock.cs").read_text()
    (out / "Clock.cs").write_text(clock[clock.index("static partial class BodyPartMotion"):])
    timeline = "--long-save" in sys.argv[2:]
    if timeline:
        stances = (src / "WeaponStances59.cs").read_text()
        parts.append(between(stances, " sealed class AbilityShot {", " static bool MatchesWeapon("))
        parts.append(between(stances, " static void AbilityShotPostfix(", " static Verb ResolveWeaponVerb("))
        shutil.copy(here / "TimelineHost.cs", out)
    (out / "Motion.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class WeaponEquipment59 {\n" +
                                  "\n".join(parts) + "\n}")
    for name in ("ElasticSignal52.cs", "WeaponCombatSignal59.cs"):
        (out / name).write_text((src / name).read_text().replace("namespace RatkinFacePlaybackTest;", ""))
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here / ("Timeline.cs" if timeline else "Program.cs"), out / "Program.cs")
    shutil.copy(here.parent / "DailyHands/test.csproj", out)
    flags = []
    if context:
        flags.append("FIGURE_PASS")
    if has_motion_scope:
        flags.append("MOTION_SCOPE")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp,
                             "-p:NuGetAudit=false", "-p:DefineConstants=" + "%3B".join(flags)]).returncode)
