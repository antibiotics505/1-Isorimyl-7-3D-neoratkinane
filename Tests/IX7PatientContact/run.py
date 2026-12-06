"""Measure the caregiver's submitted hand centres before the patient has been redrawn."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
shared = here.parent / "DailyHands"
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

with TemporaryDirectory(prefix="patient-contact-") as temp:
    out = Path(temp)
    subprocess.run([sys.executable, shared / "compile.py", repo, out], check=True)
    daily = (repo / "Source/DailyHands.cs").read_text()
    playback = (repo / "Source/Playback.cs").read_text()
    rest = (repo / "Source/BedRest.cs").read_text()
    for name in ("Fixture.cs", "HandDrawFixture.cs", "test.csproj"):
        shutil.copy(shared / name, out)
    shutil.copy(here.parent / "IX7StationStool/Host.cs", out / "Jobs.cs")
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here / "Program.cs", out)
    def emit(name, members):
        (out / (name + ".cs")).write_text("using System.Runtime.CompilerServices;\nnamespace Fixture;\nstatic partial class " +
                                          name + " {\n" + "\n".join(members) + "\n}\n")
    emit("DailyHands", [block(daily, sig) for sig in (
        "internal static Act Select(", "static Act SelectToil(", "static bool AtRecipeStool(", "static void DrawStool(")])
    frames = playback[playback.index(" public static readonly Dictionary<int,Matrix4x4> BodyFrames="):
                      playback.index(" public static int DrawCalls")]
    # The actual patient provider prepares its bed pose and publishes its root.
    prepare = next(s for s in playback.splitlines() if "if(f.Lying)BedRest.PrepareFigure(" in s)
    root = next(s for s in playback.splitlines() if "DailyHands.PassengerBody(f,BodyProfile53.Root(f))" in s).split(";")[0]
    root = root.replace("body=drawnBody=", "body=")
    remember = next(s for s in playback.splitlines() if "RememberBodyFrame(f.Pawn,body)" in s)
    remember = remember[remember.index("RememberBodyFrame("):].split(";")[0]
    emit("PlaybackMod", [frames, "internal static void DrawInBed(FigureFrame f){BedRest.BeginFigure(f.Pawn);",
                         prepare, root + ";", remember + ";}"])
    rest_fields = block(rest, "sealed class Rest")
    state = next(s for s in rest.splitlines() if "ConditionalWeakTable<Pawn,Rest> states=" in s)
    slots = next(s for s in rest.splitlines() if "static int SleepingSlot(" in s)
    # Use the production native sleeping-slot geometry. No named pillow mesh is supplied.
    resolve = rest[rest.index("static Rest Resolve("):rest.index("   var form=Forms.For(bed);")]
    eligibility = [next(s for s in rest.splitlines() if signature in s)
                   for signature in ("internal static bool InBed(", "static bool Ours(")]
    members = [rest_fields,state,slots,*eligibility,resolve+"  } return s; }",block(rest,"internal static void PrepareFigure("),
               block(rest,"internal static void BeginFigure("),block(rest,"internal static Matrix4x4 FigureRoot(")]
    if "internal static bool TryGetPatientBody(" in rest:
        members.append(block(rest, "internal static bool TryGetPatientBody("))
    emit("BedRest",members)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp,
        "-p:DefineConstants=STATION_STOOL%3BPATIENT_CONTACT", "-p:NuGetAudit=false"]).returncode)
