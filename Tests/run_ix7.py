"""Replay the round-seven runtime regressions at their source revisions."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case, replay
from run_paired import verify

BASE = "d02f62ede7033498508fd74a8a6e4c904a2ba3b1"
CASES = {
    "RK-SETTINGS-POSTER-RELEASE": Case("OpeningViewport", "cfe3aa7e982f90faa21360a2d48d7aadb6b0229a", 8, {
        phase + " a later drag from outside cannot complete the released poster click"
        for phase in ("opening poster", "live page")
    }, args=("poster",)),
    "RK-STATION-STOOL-PAUSED-RELEASE": Case("IX7StationStool", "1d99da2bc064bebd530ab20c77ee4d4ac823a98d", 8, {
        "paused draft uses the native position and lift on the first stool-free pass",
        "paused redraw after draft follows the latest native draw position",
        "new driver on the frozen tick inherits no workstation displacement",
    }),
    "RK-TAIL-MOTION-DISCONTINUITY": Case("IX7TailResume", "e55639144de546b5fc4061406d1af6609aebc57d", 13, {
        "stationary return starts with the same mesh pose as a fresh neutral tail",
        "the existing mesh is updated on the first visible return",
        "paused redraw of the resumed pawn holds the new neutral mesh",
        "first draw in the destination map reseeds even inside the old upload slot",
        "arrival agrees with an independently drawn stationary pawn",
        "spring velocities from the departure do not reappear after resume",
    }),
    "RK-SETTINGS-DISCONNECTED-ESCAPE": Case("OpeningViewport", "f142c4dfa6bfcbd1de88ef0244a3a6494d71ab2b", 6, {
        "EOF after ready lets Escape dismiss the modal through " + route
        for route in ("IMGUI key event", "window cancel binding")
    }, args=("disconnect",)),
    "RK-CARE-PATIENT-BED-POSE": Case("IX7PatientContact", "368dadea9f22d7393a73f557e4b57686807689b8", 16, {
        action + " " + outcome
        for action in ("feeding", "tending") for outcome in (
            "after transfer uses current bed before patient redraw",
            "withdraws the old pose when the patient stops using the figure",
            "leaves an unassigned multi-slot patient at native geometry",
            "rejects the other sleeping slot of the same bed",
        )
    }),
}


def appearance_boundary(ratkin, sdk, work):
    historical = work / "historical"
    subprocess.run(["git", "-C", historical, "checkout", "--quiet", "--detach", BASE], check=True)
    suite = ratkin / "Tests/IX7AppearanceRestore/run.py"
    names = None
    valid = True
    for label, source in ((BASE[:10], historical), ("candidate", ratkin)):
        passed, names = verify("world pawn appearance", [sys.executable, suite, source], work,
                               dict(os.environ, DOTNET=sdk), label, False, 8, set(), names)
        valid &= passed
    return valid


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--case", choices=CASES, help="run one root on the incoming pair, individual fix and selected pair")
    parser.add_argument("--new-only", action="store_true", help="skip rounds one through six")
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    previous = 0
    if not args.case and not args.new_only:
        previous = subprocess.run([sys.executable, ratkin / "Tests/run_ix6.py", engine, ratkin, "--dotnet", sdk]).returncode
    with tempfile.TemporaryDirectory(prefix="ix7-") as temp:
        current = replay(engine, ratkin, sdk, Path(temp), [args.case] if args.case else CASES,
                         definitions=CASES, base=BASE)
        if not args.case:
            current |= not appearance_boundary(ratkin, sdk, Path(temp))
    return int(bool(previous or current))


if __name__ == "__main__":
    sys.exit(main())
