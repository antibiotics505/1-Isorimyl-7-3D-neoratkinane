"""Render one sampled local pose through two owned world figure transforms."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
src = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]) / "Source"
gear = (src / "WeaponEquipment59.cs").read_text()
profile = (src / "BodyProfile53.cs").read_text()

def between(text, first, after):
    i = text.index(first)
    return text[i:text.index(after, i + len(first))]

# Use an already-bound non-reloading asset with a known local pose. Keep the actual
# cache decision and fresh body assignment. Timing/asset IO and mesh backend are doubles.
decision = between(gear, " static State Pose(", "  if(s.Item!=item||s.Asset!=asset)")
store = between(gear, "  s.Frame=Time.frameCount;", "  bool available=")
grips = between(gear, " static EquipmentGrip? Grip(", " internal static (float Left,float Right) GripWeights(")
submit = between(gear, " static EquipmentVisualPart Draw(", " public static bool TryReviewDrawingBounds(")
roots = between(profile, " public static float Relative(Pawn p)", " // Physical BodySize")
aim = between(gear, "   var trueBody=Matrix4x4.Scale(", "   rotation=asset.Motion==null?")
with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    hands = (src / "EquipmentHands.cs").read_text().split("public readonly record struct EquipmentGrip(", 1)[1]
    (out / "Hands.cs").write_text("public readonly record struct EquipmentGrip(" + hands)
    (out / "Pose.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class WeaponEquipment59 {\n" +
        decision + "  s.Item=item;s.Asset=asset;\n" + store + "  BuildLocalPose(s,p);return s;\n}\n" + grips + submit +
        "\n static Matrix4x4 AimLocal(State s,Matrix4x4 body,Vector3 world){var pose=s.Pose;\n" +
        aim + "\nreturn Matrix4x4.RotateY(MathF.Atan2(direction.x,direction.z));\n}\n}")
    (out / "Root.cs").write_text("static partial class BodyProfile53 {\n" + roots + "\n}")
    for name in ("Host.cs", "Program.cs"):
        shutil.copyfile(here / name, out / name)
    shutil.copyfile(here.parent / "DailyHands/test.csproj", out / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",tmp,
                             "-p:NuGetAudit=false"]).returncode)
