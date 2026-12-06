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
decision = between(gear, " static State Pose(", "  bool available=")
grips = between(gear, " static EquipmentGrip? Grip(", " internal static (float Left,float Right) GripWeights(")
submit = between(gear, " static EquipmentVisualPart Draw(", " public static bool TryReviewDrawingBounds(")
roots = between(profile, " public static float Relative(Pawn p)", " // Physical BodySize")
aim = between(gear, "   var trueBody=Matrix4x4.Scale(", "   rotation=asset.Motion==null?")
effects = (src / "WeaponCombatEffects59.cs").read_text()
nested_effects = " static CombatFx NestedEffectHistory(" in effects
flash_start = "  var fx=nested?NestedEffectHistory" if nested_effects else "  var fx=FxFor(pawn,s.Item);"
precise_effects = "double now=BodyPartMotion.PreciseClock;" in effects
if precise_effects:
    flash_start = "  double now=BodyPartMotion.PreciseClock;\n  var fx=nested?NestedEffectHistory"
flash = between(effects, flash_start, "  // Decorative flame")
helpers = between(effects," static void DrawCombatRibbon(", " static Material CreateMuzzleFlame(")
helpers += between(effects," static void MuzzleRay(", " static void ReleaseCombatFx(")
scope = src/"WeaponFigurePass59.cs"
placement = src/"WeaponPlacement59.cs"
returned = "PlaceSample(p,s,body)" if placement.exists() else "s"
flash_entry = between(effects," static void DrawCombatEffects(","  if(!CombatEffectsEnabled||!OwnsCombatBody(pawn))")
programs = {"--fx-layers": "LayerProgram.cs", "--fx-mesh": "MeshProgram.cs", "--long-save": "TimelineProgram.cs",
            "--fx-history": "HistoryProgram.cs", "--pass": "PassProgram.cs"}
for mode_name in ("--frame-copy", "--frame-retain"):
    programs[mode_name] = "FrameBoundaryProgram.cs"
mode = sys.argv[2] if len(sys.argv)>2 else None
layers = mode in ("--fx-layers", "--frame-copy", "--frame-retain")
mesh = mode in ("--fx-mesh", "--long-save") or layers
history = mode == "--fx-history" or mesh
fx_state = between(effects, " sealed class CombatFx {", " sealed class CombatTracer")
if history:
    # Render using the real per-pawn lookup, event receipt, expiry, and early exits.
    flash = between(effects, " static void DrawCombatEffects(", "  // Decorative flame")
    flash_entry = ""
    fx_store = between(effects, " static CombatFx FxFor(", " static void CombatProjectileFx(")
    if not scope.exists():
        motion = (src / "WeaponCombatMotion59.cs").read_text()
        fx_store += between(motion, " static bool OwnsCombatBody(", " static void InitCombatCompatibility(")
    if mesh:
        fx_store += between(effects, " static void ReleaseCombatFx(", " // Review-only")
    flash = "\n static readonly Dictionary<Pawn,CombatFx> combatFx=new();\n" + fx_store + flash
if nested_effects and not history:
    flash_entry += "  bool nested=InFigurePass(pawn)&&figurePass.NestedPawn;\n"
flags=["FX_HISTORY"] if history else []
if precise_effects:
    flags.append("FX_TICKS")
if mesh:
    flags.append("FX_MESH")
with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    if scope.exists():
        body=between(scope.read_text()," partial struct EquipmentFigurePass", " static bool InstallFigurePass(")
        (out/"Scope.cs").write_text("static partial class WeaponEquipment59 {\n"+body+"}")
        flags.append("FIGURE_PASS")
    if placement.exists():
        (out/"Placement.cs").write_text("static partial class WeaponEquipment59" +
            placement.read_text().split("public static partial class WeaponEquipment59",1)[1])
        state = between(gear,"  public EquipmentPlacement LastPlacement;", " static readonly Dictionary<string,Asset> assets=")
        (out/"Fork.cs").write_text("static partial class WeaponEquipment59 {sealed partial class State {\n"+state+"}")
        flags.append("PLACEMENT")
    presentation = src / "WeaponPresentation59.cs"
    if presentation.exists():
        (out/"Presentation.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class WeaponEquipment59" +
            presentation.read_text().split("public static partial class WeaponEquipment59",1)[1])
    hands = (src / "EquipmentHands.cs").read_text().split("public readonly record struct EquipmentGrip(", 1)[1]
    (out / "Hands.cs").write_text("public readonly record struct EquipmentGrip(" + hands)
    (out / "Pose.cs").write_text("using System.Runtime.CompilerServices;\nstatic partial class WeaponEquipment59 {\n" +
        decision + "  BuildLocalPose(s,p);return "+returned+";\n}\n" + grips + submit +
        "\n static Matrix4x4 AimLocal(State s,Matrix4x4 body,Vector3 world){var pose=s.Pose;\n" +
        aim + "\nreturn Matrix4x4.RotateY(MathF.Atan2(direction.x,direction.z));\n}\n}")
    (out / "Root.cs").write_text("static partial class BodyProfile53 {\n" + roots + "\n}")
    (out / "Flash.cs").write_text("static partial class WeaponEquipment59 {\n"
        + fx_state + flash_entry + flash + "}\n" + helpers + "}")
    for name in ("Host.cs", "EffectHost.cs"):
        shutil.copyfile(here / name, out / name)
    if history:
        shutil.copyfile(here / "HistoryHost.cs", out / "HistoryHost.cs")
        clock = (src / "BodyPartMotion.Clock.cs").read_text()
        (out / "Clock.cs").write_text(clock[clock.index("static partial class BodyPartMotion"):])
    if mode == "--frame-retain":
        flags.append("RETAIN_FRAME")
    if layers:
        flags.append("FX_LAYERS")
        shutil.copyfile(here / "LayerHost.cs", out / "LayerHost.cs")
    shutil.copyfile(here / programs.get(mode,"Program.cs"), out / "Program.cs")
    shutil.copyfile(here.parent / "DailyHands/test.csproj", out / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",tmp,
                             "-p:NuGetAudit=false","-p:DefineConstants="+"%3B".join(flags)]).returncode)
