"""Replay the round-nine fixes and isolate the open-page and cross-frame consumer boundaries."""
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

BASE = "3b88522cfec467ae0985d8f7a3290f14d1a3fc1f"
CASES = {
    "RK-SETTINGS-POSTER-RELEASE": Case("OpeningViewport", "6a5cc8ee001581d4adc05000fb9ff8960133cf5e", 9, {
        "a release over close after focus left and returned between GUI calls keeps the poster open",
        "focus loss before the first browser frame cannot dismiss that live page on release",
        "a fresh down outside cannot inherit an earlier poster press",
        "without a native listener a GUI call while unfocused still retires the press",
    }, args=("poster-focus",)),
    "RK-CARE-PATIENT-BED-POSE": Case("IX7PatientContact", "4f6f019a6606db08433a7925d26ec1d589759082", 30, {
        action+" "+outcome for action in ("feeding","tending") for outcome in (
            "interrupted after preparing new bed uses native contact",
            "recorded root without takeover uses native contact",
            "rejects an identical root left by a previous pass",
            "nested interrupted pass uses native contact inside",
            "body record unavailable during teardown uses native contact",
            "load invalidation withdraws previous publication",
        )
    }, args=("--publication",)),
    "RK-SETTINGS-INPUT-BACKPRESSURE-RELEASE": Case("OpeningViewport", "eafbbbda26689e1a75a9ef2f6a06ed26a3d0b33f", 9, {
        "an accepted key receives its release once when the reader resumes",
        "an accepted pointer receives its original inside release once when the reader resumes",
        "delayed releases keep their physical order",
        "a resize retires the old hit but still delivers its release once after congestion",
    }, args=("backpressure",)),
}


def boundaries(ratkin, sdk, work):
    historical = work / "historical"
    subprocess.run(["git", "-C", historical, "checkout", "--quiet", "--detach", BASE], check=True)
    env = dict(os.environ, DOTNET=sdk)
    ok = True
    names = None
    for label, source in ((BASE[:10], historical), ("candidate", ratkin)):
        passed, names = verify("Apply result", [sys.executable, ratkin/"Tests/OpeningViewport/run.py", source, "apply-result"],
                               work, env, label, False, 6, set(), names)
        ok &= passed
    # Both policies see the same production inputs. Only the substituted consumer differs.
    for mode, mismatch in (("--frame-copy", False), ("--frame-retain", True)):
        failures = {"frame N consumed after N+1 retains its submitted data (vertex colours=False, heat parameters=False)"} if mismatch else set()
        passed, _ = verify("Waylith boundary model", [sys.executable, ratkin/"Tests/IX4EquipmentRoot/run.py", ratkin, mode],
                           work, env, mode, mismatch, 2, failures)
        ok &= passed
    return ok


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    parser.add_argument("--case", choices=CASES)
    parser.add_argument("--new-only", action="store_true", help="skip the earlier paired suites")
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    previous = 0
    if not args.case and not args.new_only:
        previous = subprocess.run([sys.executable, ratkin/"Tests/run_ix8.py", engine, ratkin, "--dotnet", sdk]).returncode
    with tempfile.TemporaryDirectory(prefix="ix9-") as temp:
        work = Path(temp)
        current = replay(engine, ratkin, sdk, work, [args.case] if args.case else CASES, definitions=CASES, base=BASE)
        if not args.case:
            current |= not boundaries(ratkin, sdk, work)
    return int(bool(previous or current))


if __name__ == "__main__":
    sys.exit(main())
