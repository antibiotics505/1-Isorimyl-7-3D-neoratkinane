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
    shutil.copy(here / "Publication.cs", out)
    def emit(name, members):
        (out / (name + ".cs")).write_text("using System.Runtime.CompilerServices;\nnamespace Fixture;\nstatic partial class " +
                                          name + " {\n" + "\n".join(members) + "\n}\n")
    emit("DailyHands", [block(daily, sig) for sig in (
        "internal static Act Select(", "static Act SelectToil(", "static bool AtRecipeStool(", "static void DrawStool(")])
    frames = playback[playback.index(" public static readonly Dictionary<int,Matrix4x4> BodyFrames="):
                      playback.index(" public static int DrawCalls")]
    # The actual patient provider prepares its bed pose and publishes its root.
    # Replay production statements in order. The fixture supplies external game
    # calls, including observation or interruption before either publication boundary.
    draw = block(playback, "Draw(FigureFrame f")
    statements = [s.strip() for line in draw.splitlines() for s in line.split(";")]
    def statement(prefix):
        return next(s for s in statements if s.startswith(prefix)) + ";"
    remember = next(s for s in statements if "RememberBodyFrame(f.Pawn,body)" in s) + ";"
    taken = next((s + ";" for s in statements if "BedRest.PublishPatientBody(" in s), "")
    reset = next((s+";" for s in statements if s.startswith("BedRest.BeginFigure(")), "")
    body = statement("var body=")
    draw_steps = [reset, statement("if(f.Lying)BedRest.PrepareFigure("), body.replace("drawnBody=", ""),
                  statement("Clothing59.PrepareCartonMotion("), remember,
                  statement("var hc=f.Pawn.story?.HairColor").split("??")[0] + ";",
                  statement("f.Hide(FigureParts.Head"), taken]
    sites = [reset, "BedRest.PrepareFigure(f,", body, "Clothing59.PrepareCartonMotion(",
             "RememberBodyFrame(f.Pawn,body)", "f.Pawn.story?.HairColor", "f.Hide(FigureParts.Head", taken]
    positions = [draw.index(site) for site in sites if site]
    if positions != sorted(positions):
        raise ValueError("Provider ordering changed: review the contact fixture")
    emit("PlaybackMod", [frames, "internal static bool DrawInBed(FigureFrame f){try{",
                         *draw_steps, "}catch(FixtureDrawError){} return f.BodyHidden;}"])
    lifecycle = (repo / "Source/BodyProfile53.cs").read_text()
    (out / "Lifecycle.cs").write_text("namespace Fixture;\n" +
        block(lifecycle, "public sealed class BodyProfileLifecycle53").replace("public sealed class", "sealed class"))
    rest_fields = block(rest, "sealed class Rest")
    state = next(s for s in rest.splitlines() if "ConditionalWeakTable<Pawn,Rest> states=" in s)
    slots = next((s for s in rest.splitlines() if "static int SleepingSlot(" in s), "")
    # Use the production native sleeping-slot geometry. No named pillow mesh is supplied.
    resolve = rest[rest.index("static Rest Resolve("):rest.index("   var form=Forms.For(bed);")]
    eligibility = [next(s for s in rest.splitlines() if signature in s)
                   for signature in ("internal static bool InBed(", "static bool Ours(")]
    members = [rest_fields,state,slots,*eligibility,resolve+"  } return s; }",block(rest,"internal static void PrepareFigure("),
               block(rest,"internal static Matrix4x4 FigureRoot(")]
    if reset:
        members.append(block(rest,"internal static void BeginFigure("))
    if "internal static bool TryGetPatientBody(" in rest:
        members.append(block(rest, "internal static bool TryGetPatientBody("))
    if "internal static void PublishPatientBody(" in rest:
        members.append(block(rest,"internal static void PublishPatientBody("))
    scoped = "static void BeginNativeDraw(" in rest
    if scoped:
        members += [next(s for s in rest.splitlines() if "record struct DrawScope(" in s),
                block(rest,"static void BeginNativeDraw("), block(rest,"static void EndNativeDraw(")]
    emit("BedRest",members)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp,
        "-p:DefineConstants=STATION_STOOL%3BPATIENT_CONTACT"+("%3BNATIVE_BED_SCOPE" if scoped else ""), "-p:NuGetAudit=false", "--", *sys.argv[2:]]).returncode)
