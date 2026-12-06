"""Compare selected production figure and pose-input paths at young and long-save times."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
src = Path(sys.argv[1]).resolve() / "Source"
shared = Path(sys.argv[2]).resolve() / "SharedCore/Source"
with TemporaryDirectory(prefix="ix11-body-") as folder:
    out = Path(folder)
    for name in ("BodyPartMotion.Clock.cs", "ElasticSignal52.cs", "ElasticIdle52.cs", "ElasticMotionInput.cs"):
        shutil.copy(src/name, out)
    shutil.copy(shared/"IdleMotion.cs", out)
    api = (shared/"BehaviorContractsV1.cs").read_text(encoding="utf-8")
    start = api.index("public sealed class IdleMotionV1 {")
    (out/"Api.cs").write_text("namespace SharedFigureRuntime.Contracts;\n" + api[start:api.index("\n}",start)+2])
    fig = (src/"ElasticMotion52.cs").read_text(encoding="utf-8")
    # All figure timing, input ownership, kinematics and output packing are production.
    # Only native registration and downstream material/mesh binding are omitted.
    body = fig[fig.index(" public static bool Enabled"):fig.index(" static readonly MaterialPropertyBlock empty=")]
    body += fig[fig.index(" static bool child57;"):fig.index(" internal static void ForgetMesh(")]
    signal = fig[fig.index(" internal static Vector4 Signal("):]
    (out/"Figure.cs").write_text("using System.Runtime.CompilerServices;\nnamespace RatkinFacePlaybackTest;\n"
                                 +"static class ElasticMotion52 {\n"+body+"}\nstatic class FigureElasticPose52 {\n"+signal)
    math = (here.parent/"BedPass/Host.cs").read_text(encoding="utf-8").split("public class JobDriver")[0]
    for name in ("Matrix4x4", "Quaternion", "Vector3"):
        math = math.replace("record struct "+name, "partial record struct "+name)
    (out/"Math.cs").write_text(math)
    shutil.copy(here/"Host.cs",out)
    hair = "--hair" in sys.argv[3:]
    if hair:
        sys.dont_write_bytecode = True
        sys.path.insert(0,str(here.parent/"EmoteEpisodes"))
        from run import block
        source = (src/"HairMotionRuntime.cs").read_text(encoding="utf-8")
        figure = block(source,"sealed class FigureState {") + block(source,"internal static Numerics.Vector3 Figure(")
        (out/"HairFigure.cs").write_text("using System.Runtime.CompilerServices;\nusing Numerics=System.Numerics;\n"
                                         +"namespace RatkinFacePlaybackTest;\nstatic class HairMotionRuntime {\n"
                                         +"static readonly ConditionalWeakTable<Pawn,FigureState> mapMotion=new();\n"+figure+"\n}")
        signal = (src/"HairMotionSignal.cs").read_text(encoding="utf-8")
        # Qualify the production numerics types inside the namespace alongside the Unity math doubles.
        (out/"HairSignal.cs").write_text(signal.replace("namespace RatkinFacePlaybackTest;",
            "namespace RatkinFacePlaybackTest;\nusing Vector3=System.Numerics.Vector3;\nusing Vector2=System.Numerics.Vector2;"))
    program = "Hair.cs" if hair else "IdleGap.cs" if "--idle-gap" in sys.argv[3:] else "Program.cs"
    shutil.copyfile(here/program,out/"Program.cs")
    shutil.copy(here.parent/"DailyHands/test.csproj",out/"Replay.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",out,"-p:NuGetAudit=false"]).returncode)
