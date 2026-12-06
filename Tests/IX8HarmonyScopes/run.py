"""Patch the selected Ratkin entry points using the released Harmony 2.4.3 scheduler."""
import hashlib
import os
import re
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
src = Path(sys.argv[1]).resolve() / "Source"
mode = sys.argv[2]
dll = Path(os.environ["HARMONY_DLL"]).resolve()
if hashlib.sha256(dll.read_bytes()).hexdigest() != "da13884801bebd9f640430ba2c21b3eebd5c75bea41a97d1c6bbdc546d99becb":
    raise SystemExit("HARMONY_DLL must point to net9.0/0Harmony.dll from the official Harmony-Fat.2.4.3.0.zip")

def before(text, first, end):
    start = text.index(first)
    return text[start:text.index(end, start)]

host = (src/"WeaponEquippedHost59.cs").read_text(encoding="utf-8")
gear = (src/"WeaponEquipment59.cs").read_text(encoding="utf-8")
with tempfile.TemporaryDirectory(prefix="ix8-harmony-") as directory:
    out = Path(directory)
    shutil.copy(dll, out/"0Harmony.dll")
    shutil.copy(src/"WeaponFigurePass59.cs",out)
    shutil.copy(src/"WeaponPresentation59.cs",out)
    shutil.copy(here/"Host.cs",out)
    shutil.copy(here/"Program.cs",out)
    methods = before(host, " static bool InstallSurfaceWitness(", " static void RemoveSurfaceWitness(")
    methods += before(host, " struct SurfaceRequest", " static EquipmentSubmissionReceipt EquippedSubmit(")
    methods += before(gear, " internal static void ObserveTakenOverFigure(", " static EquipmentGrip? Grip(")
    methods += before(gear, " static EquipmentVisualPart SubmitFigureParts(", " static void ConfigurePartDrawing(")
    methods += before(gear, " public static bool TrySocketDrawingWorld(", " public static bool TryReviewDrawingBounds(")
    combat = (src/"WeaponCombatMotion59.cs").read_text(encoding="utf-8")
    methods += before(combat, " static bool OwnsCombatBody(", " static void InitCombatCompatibility(")
    types = host[host.index("[Flags]\ninternal enum EquipmentVisualPart"):host.index("internal readonly record struct EquipmentSubmissionReceipt")]
    (out/"Gear.cs").write_text("using System.Reflection;\nusing HarmonyLib;\nusing IsoRim;\nusing UnityEngine;\nusing Verse;\n"
                               "namespace RatkinFacePlaybackTest;\n"+types+"\npublic static partial class WeaponEquipment59 {\n"+
                               methods+"\n}\n",encoding="utf-8")
    shutil.copy(here/"Replay.csproj",out)
    sdk = os.environ.get("DOTNET","dotnet")
    if mode == "compile":
        result = subprocess.run([sdk,"build",out,"--nologo","-v:q"],capture_output=True,text=True,
                                env=dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en-US", VSLANG="1033"))
        if result.returncode:
            print(result.stdout, result.stderr)
            diagnostics = {line.strip() for line in (result.stdout + result.stderr).splitlines()
                           if re.search(r"\berror\s+[A-Za-z]*\d+\s*:",line,re.IGNORECASE)}
            if not diagnostics or any(not re.search(r"Gear\.cs\(\d+,\d+\): error CS1628: .*'sceneDraw'",line)
                                      for line in diagnostics):
                raise SystemExit(2)
        print(("FAIL " if result.returncode else "PASS ")+"production surface-witness registration compiles")
        sys.exit(int(bool(result.returncode)))
    sys.exit(subprocess.run([sdk,"run","--project",out,"--",mode]).returncode)
