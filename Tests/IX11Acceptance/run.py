"""Replay a single native setting gesture or the first post-transfer caregiver draw."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent))
from run_paired import verify

UAT = "5126839fd92cb984569fc9a7d41723572f21e9ce"
R10 = "befe9a7ce6cc0fbef44ac66e59904d7a770335c9"
CASES = {
    "number": ("IX10NumberStep", "--roundtrip", 5, {
        "opposite clicks clear the pending badge",
        "returning to the saved value leaves Apply disabled",
    }),
    "bed": ("IX7PatientContact", "--first-draw", 6, {
        "tending first post-transfer hand submissions use native B",
        "feeding first post-transfer hand submissions use native B",
    }),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("case", choices=CASES)
    parser.add_argument("--ratkin", type=Path, default=here.parents[1], help="full Ratkin candidate checkout")
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("need the .NET 9 SDK")
    ratkin = args.ratkin.resolve()
    head = subprocess.check_output(["git", "-C", ratkin, "rev-parse", "HEAD"], text=True).strip()
    subprocess.run(["git", "-C", ratkin, "merge-base", "--is-ancestor", R10, head], check=True)
    revisions = [("UAT", UAT), ("R10", R10)]
    if head != R10:
        revisions.append(("candidate", head))
    suite, mode, count, red = CASES[args.case]
    env = dict(os.environ, DOTNET=sdk, PYTHONUTF8="1", PYTHONDONTWRITEBYTECODE="1",
               DOTNET_CLI_TELEMETRY_OPTOUT="1")
    with tempfile.TemporaryDirectory(prefix="ix11-accept-") as temp:
        work = Path(temp)
        source = work/"source"
        subprocess.run(["git", "clone", "--quiet", "--no-checkout", "--no-hardlinks", ratkin, source], check=True)
        ok = True
        names = None
        for label, revision in revisions:
            subprocess.run(["git", "-C", source, "checkout", "--quiet", "--detach", revision], check=True)
            command = [sys.executable, here.parent/suite/"run.py", source, mode]
            passed, names = verify(args.case, command, work, env, f"{label} {revision}", revision==UAT, count, red, names)
            ok &= passed
    return int(not ok)


if __name__ == "__main__":
    sys.exit(main())
