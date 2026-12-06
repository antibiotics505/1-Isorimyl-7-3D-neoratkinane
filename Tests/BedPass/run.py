"""Execute the bed figure pass and its placement consumers with deterministic host geometry."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
bed = (repo / "Source/BedRest.cs").read_text()
playback = (repo / "Source/Playback.cs").read_text()

def part(source, start, stop):
    p = source.index(start)
    return source[p:source.index(stop, p)]

sleep = "--sleep" in sys.argv[2:]
engine = Path(sys.argv[2]).resolve() if len(sys.argv) > 2 and not sleep else None
provider = here.parent / "IX5BedProvider"
members = [
    part(bed, " sealed class Rest", " // Keep the native"),
    part(bed, " static void AlignBlanket(", " internal static void Init("),
    part(bed, " internal static void PrepareFigure(", " // Only the upper body"),
    part(bed, " internal static Matrix4x4 FigureRoot(", " static bool ShowBody("),
    bed[bed.index(" static Matrix4x4 BedRotation("):bed.rindex("}")],
]
# Include the actual pre-eligibility calls and guard, followed by the figure's bed preparation.
signature = "static bool Draw" if "static bool Draw(FigureFrame f" in playback else "static void Draw"
entry = part(playback, signature + "(FigureFrame f", "  try{")
# The bed fixture only observes the lifecycle and discards the equipment body output.
entry = entry.replace(",out Matrix4x4 drawnBody", "").replace("  drawnBody=default;", "")
end = "\nreturn replacedBody;" if signature == "static bool Draw" else ""
prepare = next(line for line in playback.splitlines() if "BedRest.PrepareFigure(f," in line)
with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    (tmp / "Bed.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class BedRest {\n"
                                 + "\n".join(members) + "\n}")
    (tmp / "Draw.cs").write_text("static partial class PlaybackMod {\n public " + entry + prepare + end + "\n}}")
    shutil.copyfile(here / "Host.cs", tmp / "Host.cs")
    if engine:
        shared = engine / "SharedCore/Source"
        registry = (shared / "PawnFigureOwnership.cs").read_text()
        contracts = (shared / "ConsumerContractsV1.cs").read_text()
        (tmp / "Registry.cs").write_text(
            "using System.Collections.Concurrent;\nstatic partial class PawnFigureOwnership {\n"
            + part(registry, "    internal sealed class Registration", "    static MethodInfo")
            + part(registry, "    internal static object Register(", "    static void Init(")
            + part(registry, "    static void BeginRacePolicy(", "    static IEnumerable")
            + registry[registry.index("    static Registration GetProvider"):]
            + part(contracts, "public sealed class FigureRegistrationV1", "/// <summary>V1 declarations"))
        (tmp / "Hook.cs").write_text("static partial class BedRest {\n"
            + part(bed, " internal static void HookBlanket(", " static void AlignBlanket(") + "\n}")
        (tmp / "Register.cs").write_text("static partial class PlaybackMod {\n"
            + part(playback, " static FigureRegistrationV1 ratkinFigure;", " public PlaybackMod(") + "\n}")
        shutil.copyfile(provider / "Provider.cs", tmp / "Provider.cs")
        shutil.copyfile(provider / "Program.cs", tmp / "Program.cs")
        (tmp / "Config.cs").write_text("global using System.Reflection;\n")
    else:
        shutil.copyfile(here / ("SleepProgram.cs" if sleep else "Program.cs"), tmp / "Program.cs")
    shutil.copyfile(here.parent / "DailyHands/test.csproj", tmp / "Test.csproj")
    command = [os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp, "-p:NuGetAudit=false"]
    if engine:
        command.append("-p:DefineConstants=PAIRED")
    sys.exit(subprocess.run(command).returncode)
