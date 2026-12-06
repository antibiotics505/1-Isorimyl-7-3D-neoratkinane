"""Compile the normal stance sampler and read the equipment part it places."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import shutil
import subprocess
import sys

here=Path(__file__).resolve().parent
src=(Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here.parents[1])/"Source"
gear=(src/"WeaponEquipment59.cs").read_text(encoding="utf-8")
stance=(src/"WeaponStances59.cs").read_text(encoding="utf-8")
melee=(src/"WeaponMeleeMotion59.cs").read_text(encoding="utf-8")
assert "ApplyStances(f,s,shown,heldContact,rotation,abilityShotTick,declaredStowed);" in gear
def region(source,start,end):
    lo=source.index(start)
    return source[lo:source.index(end,lo+len(start))]
with TemporaryDirectory(prefix="ix11-stance-") as temp:
    out=Path(temp)
    # Bind the existing inventory seed, stance state, full pose sampler and melee arc.
    pieces=[region(stance," sealed class DrawWaypointData"," sealed class AbilityShot"),
            region(stance," static void ApplyStances("," static void ValidateGripBlend("),
            region(melee," static readonly Vector2[] meleeWind"," static Matrix4x4 MeleeBody(")]
    if " static double StanceClock(" in stance:
        pieces.append(next(l for l in stance.splitlines() if " static double StanceClock(" in l))
    pieces.append(next(l for l in stance.splitlines() if " static float GripBlend(" in l))
    pieces.append("static void SeedMounted(State s){"+region(gear,"    int tick=Find.TickManager.TicksGame;","   }")+"}")
    header="static partial class WeaponEquipment59 {\n"
    (out/"Live.cs").write_text(header+"\n".join(pieces)+"}\n",encoding="utf-8")
    clock=(src/"BodyPartMotion.Clock.cs").read_text(encoding="utf-8")
    (out/"Clock.cs").write_text(clock.replace("using UnityEngine;","").replace("using Verse;","").replace("namespace RatkinFacePlaybackTest;",""),encoding="utf-8")
    for n in ("Host.cs","Program.cs"):
        shutil.copy(here/n,out)
    shutil.copy(here.parent/"DailyHands/test.csproj",out)
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",temp,"-p:NuGetAudit=false"]).returncode)
