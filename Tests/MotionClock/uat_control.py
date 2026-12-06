"""Run the candidate's clock assertions against the exact public UAT methods (expected exit 1)."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

PROJECT = Path(__file__).resolve().parent
ROOT = PROJECT.parent.parent
UAT = "28897972895844a982899e5947fd648567548b44"


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--revision", default=UAT, help="public revision to test")
parser.add_argument("--long-save", action="store_true", help="run the late-tick diagnostic")
args = parser.parse_args()

def source(name):
    return subprocess.check_output(
        ["git", "show", f"{args.revision}:Source/{name}"], cwd=ROOT, text=True
    )


with tempfile.TemporaryDirectory() as temp:
    root = Path(temp)
    src = root / "Source"
    src.mkdir()
    # UAT kept the clock inside the DG animation adapter. Extract its original
    # fields and methods so this control needs no optional DG or game assembly.
    if subprocess.run(["git", "cat-file", "-e", f"{args.revision}:Source/BodyPartMotion.Clock.cs"],
                      cwd=ROOT, stderr=subprocess.DEVNULL).returncode == 0:
        clock_source = source("BodyPartMotion.Clock.cs")
    else:
        body = source("BodyPartMotion.cs")
        fields = [line for line in body.splitlines()
                  if "ReviewTick=float.NaN" in line or "static int lastTick=" in line]
        assert len(fields) == 2
        clock = body[body.index(" static float Now()"):body.index(" public static bool TailAllowed")]
        clock_source = ("using UnityEngine;\nusing Verse;\nnamespace RatkinFacePlaybackTest;\n"
                        + "static class BodyPartMotion {\n" + "\n".join(fields) + "\n" + clock + "}\n")
    (src / "BodyPartMotion.Clock.cs").write_text(clock_source, encoding="utf-8")
    signal_source = source("ElasticSignal52.cs")
    (src / "ElasticSignal52.cs").write_text(signal_source, encoding="utf-8")
    result = subprocess.run([
        os.environ.get("DOTNET", "dotnet"), "run", "--project", str(PROJECT),
        f"-p:SourceRoot={root}", *(["-p:DefineConstants=LEGACY_CLOCK"] if "SamplePrecise(" not in signal_source else []),
        "--artifacts-path", str(root / "artifacts"),
        *(["--", "--long-save"] if args.long_save else []),
    ])
    raise SystemExit(result.returncode)
