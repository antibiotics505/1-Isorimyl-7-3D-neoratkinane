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
parser.add_argument("--revision", default=UAT, help="public UAT revision with the original inline clock")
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
    body = source("BodyPartMotion.cs")
    fields = [line for line in body.splitlines()
              if "ReviewTick=float.NaN" in line or "static int lastTick=" in line]
    assert len(fields) == 2
    clock = body[body.index(" static float Now()"):body.index(" public static bool TailAllowed")]
    (src / "BodyPartMotion.Clock.cs").write_text(
        "using UnityEngine;\nusing Verse;\nnamespace RatkinFacePlaybackTest;\n"
        + "static class BodyPartMotion {\n" + "\n".join(fields) + "\n" + clock + "}\n",
        encoding="utf-8",
    )
    (src / "ElasticSignal52.cs").write_text(source("ElasticSignal52.cs"), encoding="utf-8")
    result = subprocess.run([
        os.environ.get("DOTNET", "dotnet"), "run", "--project", str(PROJECT),
        f"-p:SourceRoot={root}", "--artifacts-path", str(root / "artifacts"),
        *(["--", "--long-save"] if args.long_save else []),
    ])
    raise SystemExit(result.returncode)
