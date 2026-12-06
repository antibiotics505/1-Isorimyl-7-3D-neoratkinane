"""Replay the fifth IX batch on the incoming pair, individual fixes and final checkouts."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case, replay

BASE = "c67fa34aba01c2f5e81fb2a6c55405ccc56e57f5"
TEXTURE_FIX = "4b8029b917339845e6a37794e40cd829dc706431"
INPUT_FIX = "8afc6c503abc502a4ee5195f5e2814f07f9eb992"
CASES = {
    "RK-VIEWPORT-RETAIN-PRESENTED-TEXTURE": Case("OpeningViewport", TEXTURE_FIX, 7, {
        "narrow retains the drawn pixels after a failed same-size mount",
        "failed successor mount retains the preceding complete texture",
        "reverse resize before first exact successor still fits the preceding texture",
    }, args=("texture",)),
    "RK-VIEWPORT-OWNED-INPUT-RELEASE": Case("OpeningViewport", INPUT_FIX, 12, {
        "short shrink sends one outside release without a stale hit for delayed=False",
        "short shrink sends one outside release without a stale hit for delayed=True",
        "an issued resize preserves ownership until physical mouse up",
        "a held guest key is released once during the freeze without sending the blocked key",
        "a real key release during restored-size settling reaches the guest",
        "capture held through recovery ends only on physical release outside the obsolete hit",
    }, args=("input",), extra_control=TEXTURE_FIX),
    "RK-BED-NATIVE-PROVIDER-PASS": Case("BedPass", "a2571efcaec7628cbf3b34c0d1ccc00ae3d3fbe4", 21, {
        mode+" "+outcome for mode in ("native race policy","provider unready") for outcome in (
            "uses native blanket coordinates","releases body and head geometry",
            "restores eligibility without reviving an old placement")
    } | {
        "nested skipped pass uses the native blanket","nested owned slot leaves outer placement intact",
        "same bed reassignment before the cover preserves native coordinates",
        "unassigned double bed before the cover preserves native coordinates",
    }, paired=True),
    "RK-WORK-TOOL-DRAW-SCOPE": Case("WorkToolPass", "08de7e8d8cea01cbb8623e4fd9c7ac9426ec2687", 20, {
        path+" "+outcome for path in ("work","daily") for outcome in (
            "equal label different model retains native","skipped offer cannot resubmit previous tool",
            "skipped offer retains native in paused repaint","same pawn nested skip retains native",
            "outer completed claim survives nested fault","inner attachment grants no permission to outer",
            "outer attachment resumes original model")
    }, args=("--scope",)),
    "RK-DEPTH-SURFACE-CAPTURE-FRAME": Case("EmoteCompositeRefresh", "6a638e57b71695b41fd4aacf1e67f0848669c2a9", 15, {
        source+" "+outcome for source in ("mesh","transform","material") for outcome in (
            "equal-count replacement reaches the presented target","replacement repaints exactly once",
            "unchanged repeat keeps the completed render")
    }, args=("--depth",)),
    "RK-CARRY-LATE-CARGO-GEOMETRY": Case("IX5CarryGeometry", "60898b8f8e4ab189ea5ec8e158f8756474839d3f", 19, {
        source+" "+outcome for source in ("graphic","material","solid") for outcome in (
            "arrives during the paused carry and supplies both hands","recovery publishes the live cargo anchor",
            "repeat uses the established contacts","recovered cargo stays attached on the next draw")
    }),
    "RK-HAND-DRAW-REENTRANT-CENTRES": Case("IX5NestedHands", "e9bc6112973b1e9bac263e3da5598e4639420bf8", 12, {
        "free hands outer left mesh resumes its sampled centre","free hands outer right mesh resumes its sampled centre",
        "one-hand grip outer left mesh resumes its sampled centre","resolver sees outer pose and centres again after nested fault",
    }),
    "RK-OPENING-DEFERRED-READY-FRAME": Case("OpeningViewport", "375ccb49ffc75a4ff084a68c24d0b4760e5f7ac8", 6, {
        "first exact draw of a waiting readiness frame completes opening without recapture",
    }, args=("opening",), extra_control=INPUT_FIX),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--case", choices=CASES, help="replay one named root and its controls")
    parser.add_argument("--new-only", action="store_true", help="skip earlier rounds")
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    previous = False
    if not args.case and not args.new_only:
        command = [sys.executable, ratkin / "Tests/run_ix4.py", engine, ratkin, "--dotnet", sdk]
        previous = subprocess.run(command).returncode != 0
    with tempfile.TemporaryDirectory(prefix="ix5-") as temp:
        current = replay(engine, ratkin, sdk, Path(temp), [args.case] if args.case else CASES,
                         definitions=CASES, base=BASE)
    return int(previous or current)


if __name__ == "__main__":
    sys.exit(main())
