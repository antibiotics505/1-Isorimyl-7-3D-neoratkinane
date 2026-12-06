"""Replay the round-eight regressions on public source and the pinned Harmony runtime."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case, replay

BASE = "6c03e9cec6cfd65849d8987a05ce09776f320a85"
BUILD = "f8ce63c2d19b3b985494cee53410e908829cc9ad"
CASES = {
    "RK-SURFACE-WITNESS-REGISTRATION-BUILD": Case("IX8HarmonyScopes", BUILD, 1, {
        "production surface-witness registration compiles",
    }, args=("compile",)),
    "RK-COMBAT-RIBBON-QUEUED-MESH": Case("IX4EquipmentRoot", "de6c1aa1d0481a3cc9905aaf46e0e4fdbae8d658", 15, {
        "both outer layers use the outer submission mesh after reentry",
        "outer glow carries the outer vertex fade after reentry",
        "a returning synchronous heat sink reads its original shader parameters",
        "late first heat retains its colour and distortion after the next call",
        "late second heat retains its separate fade after its glow",
    }, args=("--fx-layers",), extra_control="241d8ffab583e74831bf3d3d6da82fcc0cfe2446"),
    "RK-SETTINGS-ACCEPTED-APPLY-TEARDOWN": Case("OpeningViewport", "4d1e224c591caf0bb158348431d53675824fcaf7", 11, {
        route+" commits the two accepted revisions in order exactly once"
        for route in ("native close", "EOF then Escape")
    }, args=("apply-close",)),
    "RK-BED-SLEEP-ONSET-SETTLE": Case("BedPass", "27b2acc5547a9d2543fa02731ad54ec3e1ec7a82", 12, {
        "entering sleep on a frozen tick preserves the outgoing body and head",
        "the first advancing sleep tick settles both angles toward level",
        "the initial quiet sleep phase settles its previous head lead",
        "paused quiet sleep holds the neutral head and body",
        "the middle of quiet sleep has no old head offset",
        "resuming sleep after a brief wake clears the prior turn",
    }, args=("--sleep",)),
    "RK-EQUIPMENT-FIGURE-TAKEOVER": Case("IX8HarmonyScopes", "def93767fc9c2308f3ed1f0cc84c990f8bbd2b5b", 23, {
        "LaterFinalizerFault middle B recovers its own equipment after inner A",
        "LaterFinalizerFault outer A recovers its own equipment after middle B",
        "LaterFinalizerFault an event sees a socket only from a completed draw",
    }, args=("figure",)),
    "RK-EQUIPMENT-SCENE-SURFACE-WITNESS": Case("IX8HarmonyScopes", "9f5c93409c6c3977cc8ce3e087e9803ee145dde1", 12, {
        "LaterFinalizerFault outer equipment receipt acknowledges its actual scene submission",
    }, args=("surface",), extra_control="def93767fc9c2308f3ed1f0cc84c990f8bbd2b5b"),
}
# The incoming source fails inside the registration method before a detour can run.
DISPATCH_BASE = {"RK-EQUIPMENT-FIGURE-TAKEOVER", "RK-EQUIPMENT-SCENE-SURFACE-WITNESS"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    parser.add_argument("--harmony", default=os.environ.get("HARMONY_DLL"), type=Path,
                        help="net9.0/0Harmony.dll from the official Harmony 2.4.3.0 Fat distribution")
    parser.add_argument("--case", choices=CASES, help="select one ledger entry")
    parser.add_argument("--new-only", action="store_true", help="skip rounds one through seven")
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    keys = [args.case] if args.case else list(CASES)
    if any(CASES[key].suite == "IX8HarmonyScopes" for key in keys):
        if not args.harmony or not args.harmony.is_file():
            parser.error("supply --harmony PATH or HARMONY_DLL for the pinned Harmony replay")
        os.environ["HARMONY_DLL"] = str(args.harmony.resolve())
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    failed = False
    if not args.new_only and not args.case:
        failed = subprocess.run([sys.executable, ratkin / "Tests/run_ix7.py", engine, ratkin, "--dotnet", sdk]).returncode != 0
    for base, group in ((BASE, [key for key in keys if key not in DISPATCH_BASE]),
                        (BUILD, [key for key in keys if key in DISPATCH_BASE])):
        if group:
            with tempfile.TemporaryDirectory(prefix="ix8-") as work:
                failed |= bool(replay(engine, ratkin, sdk, Path(work), group, definitions=CASES, base=base))
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
