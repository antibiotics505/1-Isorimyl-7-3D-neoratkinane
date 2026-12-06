"""Draw a synthetic skinned tail through the production figures' tail entry and motion clock."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
src = repo / "Source"
runtime = (src / "TailRuntime.cs").read_text()

with tempfile.TemporaryDirectory(prefix="tail-resume-") as temp:
    out = Path(temp)
    # Replace the proprietary asset loader, keeping the entire live instance,
    # mesh update and draw path (including visibility and LOD decisions).
    fields = runtime[runtime.index(" static Material outline;"):runtime.index(" static Matrix4x4[] Matrices(")]
    fields += runtime[runtime.index(" static Mesh fallbackStanding"):runtime.index(" static void SetMaterial(")]
    methods = runtime[runtime.index(" internal static void UseGame("):runtime.index(" public static object VerifyBuffers(")]
    (out / "Runtime.cs").write_text("namespace RatkinFacePlaybackTest;\nstatic partial class TailRuntime {\n"
                                    + fields + methods + "\n}\n")
    for name in ["TailMotionDriver.cs", "BodyPartMotion.Clock.cs"]:
        shutil.copy(src / name, out)
    # Use the existing fixture's System.Numerics matrix math. Add only the
    # vector normalization, inverse, and quaternion composition this skin uses.
    math = (here.parent / "BedPass/Host.cs").read_text()
    math = math[:math.index("public class JobDriver")]
    math = math.replace("public record struct Vector3", "public partial record struct Vector3")
    for name in ["Quaternion", "Matrix4x4"]:
        math = math.replace(f"record struct {name}", f"partial record struct {name}")
    math = math.replace("static class Mathf", "static partial class Mathf")
    (out / "Math.cs").write_text(math)
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here / "Program.cs", out)
    shutil.copy(here.parent / "DailyHands/test.csproj", out)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp,
                             "-p:NuGetAudit=false"]).returncode)
