"""Run the complete cargo grip and anchor implementation using a late-bound host graphic."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve()
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

with TemporaryDirectory(prefix="cargo-graphics-") as temp:
    out = Path(temp)
    shared = (here.parent / "DailyHands/Fixture.cs").read_text(encoding="utf-8")
    # The shared fixture's identity transform is sufficient for a stationary hauler.
    types = [block(shared, prefix) for prefix in (
        "struct Vector3(", "struct Quaternion {", "struct Matrix4x4 {", "static class Mathf {",
        "partial class HandPlacement {", "readonly record struct IntVec3(")]
    (out / "Math.cs").write_text("global using Fixture;\nnamespace Fixture;\n" +
        "\n".join(types), encoding="utf-8")
    shutil.copyfile(repo / "Source/CarryWearHands.cs", out / "CarryWearHands.cs")
    draw = sys.argv[2:] == ["--long-save"]
    if draw or sys.argv[2:] == ["--reach"]:
        equipment = (repo / "Source/EquipmentHands.cs").read_text(encoding="utf-8")
        definitions = equipment[equipment.index("public readonly record struct EquipmentGrip("):]
        (out / "Equipment.cs").write_text(
            "global using static RatkinFacePlaybackTest.EquipmentTypes;\nnamespace RatkinFacePlaybackTest;\n"
            "static class EquipmentTypes {\n" + definitions + "\n}", encoding="utf-8")
        shutil.copy(here / ("LongSaveProgram.cs" if draw else "ReachProgram.cs"), out / "Program.cs")
    else:
        shutil.copy(here / "Program.cs", out)
    if draw:
        shutil.copy(repo / "Source/BodyPartMotion.Clock.cs", out)
        poses = (repo / "Source/HandPoses.cs").read_text(encoding="utf-8")
        motion = (repo / "Source/HandMotion.cs").read_text(encoding="utf-8")
        (out/"HandDraw.production.cs").write_text("using RatkinFacePlaybackTest;\nnamespace Fixture;\nstatic partial class HandPoses {\n" +
            "[ThreadStatic] static bool drawingHands;\n" + block(poses,"public static void Draw(FigureFrame f,") +
            block(poses,"static void DrawHands(FigureFrame f,") + "\n}\n", encoding="utf-8")
        (out/"HandTransition.production.cs").write_text("namespace Fixture;\nstatic partial class HandMotion {\n" +
            "\n".join(block(motion, sig) for sig in ("static float Smooth(", "public static Vector3 TransitionFromSide(", "public static Vector3 Transition(")) + "\n}", encoding="utf-8")
        fixture = (here.parent / "DailyHands/HandDrawFixture.cs").read_text(encoding="utf-8")
        declarations = ("class Part(", "class Material {", "class MaterialPropertyBlock {", "struct Vector4 {",
            "static class FaceSelfShadowOwners {", "static class Graphics {", "class DrawFailure :", "static class ElasticMotion52 {",
            "static partial class HandPoses {", "partial class HandPlacement {", "static class BodyVariants53 {",
            "static partial class HandMotion {", "static class UnsupportedParts {")
        (out/"DrawSurfaces.cs").write_text("namespace Fixture;\n" + "\n".join(block(fixture,sig) for sig in declarations),encoding="utf-8")
        shutil.copy(here / "DrawHost.cs", out)
    shutil.copy(here / "Host.cs", out)
    shutil.copy(here.parent / "EmoteEpisodes/Regression.csproj", out)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(out), "-p:NuGetAudit=false", *(["-p:DefineConstants=CARGO_DRAW"] if draw else [])]).returncode)
