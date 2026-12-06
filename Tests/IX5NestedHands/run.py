"""Submit real hand draw matrices through a synchronous optional grip resolver."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
shared = here.parent / "DailyHands"
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
source = (repo / "Source/EquipmentHands.cs").read_text()
carry = (repo / "Source/CarryWearHands.cs").read_text()
# Integrate the actual carry interpolation into the shared figure fixture with
# fixed target contacts and a controlled, partial carry weight.
carry_blend = carry[carry.index("  float front=Math.Max(fit.TransitFront"):carry.index(" static float Ease(")]
records = source[source.index("public readonly record struct EquipmentGrip("):]
with tempfile.TemporaryDirectory() as temp:
    out = Path(temp)
    subprocess.run([sys.executable, shared / "compile.py", repo, out], check=True)
    for name in ("Fixture.cs", "HandDrawFixture.cs", "test.csproj"):
        shutil.copyfile(shared / name, out / name)
    (out / "Equipment.cs").write_text("global using static Fixture.EquipmentFixture;\nnamespace Fixture;\n"
        "static class EquipmentFixture {\n" + records + "\n}\n")
    (out / "Carry.cs").write_text("""namespace Fixture;
static class CarryWearHands {
    public static Pawn PartialCarry;
    static string LastKind;
    static int LastStyle;
    public static float LastWeight;
    public static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,ref Vector3 left,ref Vector3 right,bool otherOwner){
        LastWeight=0;
        if(otherOwner||f.Pawn!=PartialCarry)return false;
        var s=(Left:new Vector3(-.3f,.4f,.3f),Right:new Vector3(.3f,.4f,.3f),Weight:1f/11f,Kind:"carry");
        int style=0;
""" + carry_blend + "}\n")
    shutil.copyfile(here / "Program.cs", out / "Program.cs")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp,
                             "-p:DefineConstants=NESTED_HANDS", "-p:NuGetAudit=false"]).returncode)
