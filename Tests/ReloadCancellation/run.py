"""Exercise cached pose sampling and deferred submit against the requested source tree."""
from pathlib import Path
import os
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "ReloadHandoff"))
from run import between, prepare

repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parent.parent
src = repo / "Source"
pose = (src / "WeaponEquipment59.cs").read_text()
mount = (src / "WeaponEquippedHost59.cs").read_text()
reload = (src / "WeaponReload59.cs").read_text()
prefix = between(pose, " static State Pose(", "  if(s.Item!=item||s.Asset!=asset)")
placed = src / "WeaponPlacement59.cs"
returned = "s"
placement_helpers = ""
if placed.exists():
    # This fixture substitutes matrices while preserving the pass's actual state selection.
    prefix = between(pose, " static State Pose(", "  if(s.SharedSample){") + "  s.ObservedReload=reloadInput;s.ReloadFigureVisible=reloadFigureVisible;\n"
    placement_helpers = between(placed.read_text(), " static State StateForFigure(", " static EquipmentPlacement PlacementFor(")
    placement_helpers += """
    partial struct EquipmentFigurePass { internal bool HasState,Placed; }
    internal partial class State { public bool Sampling; public State Fork()=>throw new InvalidOperationException(); }
    static State PlaceSample(Pawn p,State s,Matrix4x4 body){
        if(InFigurePass(p))figurePass.Placed=true;
        return s;
    }
    """
    returned = "PlaceSample(p,s,body)"
read_phase = between(pose, "  bool reloading=ReloadPhase(", "  bool held=")
submit = " static EquipmentVisualPart SubmitFigureParts("
legacy = between(pose, submit if submit in pose else " static bool NativePrefix(", " static void ConfigurePartDrawing(")
modern = between(mount, " static EquipmentSubmissionReceipt EquippedSubmit(", " static bool EquippedAim(")
popup = between(pose, " internal static bool TryReadPopupWeapon(", " public static object Snapshot(")
receipts = mount[mount.index("[Flags]\ninternal enum EquipmentVisualPart"):]
scope = src / "WeaponFigurePass59.cs"
context = between(scope.read_text()," partial struct EquipmentFigurePass"," static bool InstallFigurePass(") if scope.exists() else ""
# CarriedPrefix first evaluates the bound load. Distinct host loose paths follow
# after our fallback witness; geometry and native submission remain host doubles.
carried = between(reload, " static bool CarriedPrefix(", "  var item=carrier.carryTracker")
weights = between(pose, " internal static (float Left,float Right) GripWeights(", " internal static EquipmentGrips Merge(")
generated = f"""using System.Runtime.CompilerServices;
using static Fixture.ReloadTypes;
namespace Fixture;
{receipts}
static partial class WeaponEquipment59 {{
{context}
{placement_helpers}
{weights}
{prefix}
    s.Asset=asset;s.Item=item;s.Frame=Time.frameCount;Builds++;
{read_phase}
    s.Pose.ReloadProgress=reloadProgress;
    s.Pose.CarriedItem=reloadAmmo;s.Pose.CarriedPart=null;s.Pose.Reload=reloadFrame;
    s.Pose.Parts["body"].Visible=ShowPart;
    ReloadAttachment.Bind(s.Pose);
    return {returned};
 }}
{legacy}
{modern}
{popup}
{carried}
    return true;
 }}
}}
"""

with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    prepare(repo, out)
    (out / "Cancellation.production.cs").write_text(generated)
    for name in ("Host.cs", "Program.cs"):
        (out / name).write_bytes((here / name).read_bytes())
    command = [os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp,
               "-p:NuGetAudit=false", "-p:DefineConstants=RELOAD_HANDOFF%3BRELOAD_CANCELLATION"+("%3BEQUIPMENT_FIGURE_PASS" if scope.exists() else "")
               + ("%3BEQUIPMENT_CARRIED_RECEIPT" if submit in pose else "")]
    sys.exit(subprocess.run(command).returncode)
