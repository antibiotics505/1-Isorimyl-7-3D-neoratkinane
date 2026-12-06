"""Exercise the native equipment decisions down to the observed host scene draw."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve()
src = repo / "Source"
gear = (src / "WeaponEquipment59.cs").read_text(encoding="utf-8")
host = (src / "WeaponEquippedHost59.cs").read_text(encoding="utf-8")
reload = (src / "WeaponReload59.cs").read_text(encoding="utf-8")
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

def between(code, first, after):
    start = code.index(first)
    return code[start:code.index(after, start + len(first))]

with tempfile.TemporaryDirectory(prefix="ix6-surface-") as folder:
    out = Path(folder)
    parts = [block(gear, name) for name in (
        'static bool NativePrefix(', 'static int DrawPart(', 'static EquipmentVisualPart Draw(')]
    parts.extend(block(host, name) for name in (
        'static bool SubmitEquippedSurface(', 'static EquipmentSubmissionReceipt EquippedSubmit(',
        'static bool EquippedAim(', 'static bool EquippedSheath('))
    parts.append(between(reload, 'static bool CarriedPrefix(', '  var item=carrier.carryTracker')+'  return true;\n}')
    fields = 'PART_RECEIPTS' if sys.argv[2:] == ['--parts'] else ''
    if 'struct SurfaceRequest' in host:
        parts.append(between(host,' struct SurfaceRequest',' static bool SubmitEquippedSurface('))
        fields+=";SURFACE_WITNESS"
        if "void LeaveSurface(ref bool __state)" in host:
            fields+=";SURFACE_RELEASE_ONCE"
    else:
        parts.append("static bool waitingForSurface,acceptedSurface;")
        parts.append(between(host, 'static void NoteSurfaceSubmission(', ' static bool SubmitEquippedSurface('))
    if 'static EquipmentVisualPart SubmitFigureParts(' in gear:
        parts.append(block(gear,'static EquipmentVisualPart SubmitFigureParts('))
        fields+=";FIGURE_RECEIPT"
    if (src/'WeaponPresentation59.cs').exists():
        fields+=';SURFACE_PRESENTATION'
    if (src/'WeaponPlacement59.cs').exists():
        fields+=';SURFACE_PLACEMENT'
    if 'FigureOwner(' in parts[0]:
        fields+=";FIGURE_OWNER"
    (out/'Equipment.cs').write_text('using System.Runtime.CompilerServices;\nstatic partial class WeaponEquipment59 {\n' +
        '\n'.join(parts)+'\n}\n'+host[host.index('[Flags]\ninternal enum EquipmentVisualPart'):],encoding='utf-8')
    for name in ('Host.cs','Program.cs'):
        shutil.copy(here/name,out)
    shutil.copy(here.parent/'EmoteEpisodes/Regression.csproj',out)
    sys.exit(subprocess.run([os.environ.get('DOTNET','dotnet'),'run','--project',out,
        '-p:DefineConstants='+fields.strip(';').replace(';','%3B')]).returncode)
