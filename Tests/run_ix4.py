"""Replay the fourth IX batch on its incoming pair, each public fix and the supplied candidate."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case, ENGINE, replay
from run_paired import export_sources, verify

BASE = "bcaae4960764fb77ee6237d287d81dc4b2b00ee3"
CASES = {
    "RK-HAR-EAR-SOURCE-OWNERSHIP": Case("IX4EarOwnership", "5becef5da856d6078d3bf392c4622892fff9213b", 12, {
        "first visible replacement leaves both native body and addons unclaimed",
        "live right source swap yields ownership before native suppression",
        "a newly visible replacement resumes native drawing on the same tree",
        "unexplained missing visible node leaves native addons unclaimed",
    }),
    "RK-LABEL-SNAPSHOT-MAP": Case("IX4Labels", "f76dbc4ce7822f91fe2740b017b5049a6fe92ddc", 24, {
        mode + " " + condition for mode in ("external only", "paired") for condition in (
            "new map before label pass keeps host coordinates", "late old bubble draw cannot publish bounds",
            "first nameplate on destination uses its unobstructed row", "captured destination labels exclude departed map",
            "late speaker from old map cannot shift in new layout")
    } | {
        "external only world view before repaint cannot borrow map coordinates",
        "paired destination label still constrains the correct speaker",
        "map switch inside native label callback does not offset destination pawn",
        "interrupted old pass cannot register a destination label",
        "delayed old pawn on destination callback cannot become an obstacle",
        "active capture retains its own map while the view changes twice",
        "return to active map discards the intervening map label before GUI",
        "native chat defers with previous-frame labels from intervening map",
    }),
    "RK-EQUIPMENT-FIGURE-TAKEOVER": Case("IX4Nested", "27e8ad6b0bf4627aee94cc9717880b227167c990", 14, {
        "declined figure releases the next modern equipment capture", "declined figure releases the native sheath",
        "declined figure releases the legacy equipment draw", "declined figure submits no prior primary",
        "foreign body hide cannot authorize primary takeover", "foreign body hide cannot publish inventory mounts",
        "eligible return reacquires the legacy primary once", "next owned figure draws its own legacy primary once",
    }, extra_control="5becef5da856d6078d3bf392c4622892fff9213b"),
    "RK-NAMEPLATE-REPAINT-SNAPSHOT": Case("IX4Labels", "e512f2994e94b4a74f1edae6237fff32bce5aeb2", 24, {
        "stationary pawn does not avoid its own previous repaint",
        "second repaint preserves both legitimate neighboring rows",
        "departed pawn releases its row to a new arrival in the same frame",
        "complete repaint records only visible pawn IDs",
        "ordinary speech at the old location regains the unoccupied row",
        "ordinary speech at the new location avoids the actual nameplate",
        "late camera move updates the recorded bounds for that pawn",
        "next frame history contains the last complete repaint",
        "empty repaint clears the visible set without erasing previous-frame history",
        "a second full repaint cannot make a bubble avoid itself",
        "the same two bubbles retain their distinct rows on repaint",
        "failed bubble draw leaves the row free for a peer",
        "only successful current-pass bubbles become obstacles",
        "a postfix without a fresh layout cannot resurrect a previous bubble",
        "native chat takes the last complete external-bubble footprint from the previous frame",
        "extra repaints cannot advance the nameplate easing clock",
        "extra repaints cannot advance the bubble easing clock",
    }, args=("--repaint",), extra_control="f76dbc4ce7822f91fe2740b017b5049a6fe92ddc"),
    "RK-EQUIPMENT-POSE-FIGURE-ROOT": Case("IX4EquipmentRoot", "1262db0aab893ebc96272c7c57947b3f9842c6cd", 24, {
        placement + " " + check for placement in ("translated", "turned and resized", "profile scale alone")
        for check in ("hand keeps the sampled local grip", "queried socket uses this figure root",
                      "submitted mesh uses this figure root", "reported muzzle matches this placed mesh")
    } | {"aim translates to the current origin with its sampled direction"},
        extra_control="27e8ad6b0bf4627aee94cc9717880b227167c990"),
}


def boundary_controls(engine, ratkin, sdk, temp):
    old_engine, old_ratkin = temp / "capture-engine", temp / "control-ratkin"
    export_sources(engine, ENGINE, ["SharedCore/Source/" + name for name in
                   ("ConsumerContractsV1.cs", "PawnCommandCapture.cs")], old_engine)
    subprocess.run(["git", "clone", "--quiet", "--no-hardlinks", "--no-checkout", ratkin, old_ratkin], check=True)
    subprocess.run(["git", "-C", old_ratkin, "checkout", "--quiet", "--detach", BASE], check=True)
    failed = False
    for suite, count in (("IX4AnatomyLanguage", 6), ("IX4PreviewCapture", 5)):
        names = None
        for e, r, label in ((old_engine, old_ratkin, BASE[:10]), (engine, ratkin, "candidate")):
            sources = [e, r] if suite == "IX4PreviewCapture" else [r]
            command = [sys.executable, ratkin / "Tests" / suite / "run.py", *sources]
            passed, names = verify(suite, command, temp, dict(os.environ, DOTNET=sdk), label,
                                   False, count, set(), names)
            failed |= not passed
    return failed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--case", choices=CASES, help="only replay this root and its controls")
    parser.add_argument("--new-only", action="store_true", help="skip the preceding 250 checks")
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    failed = False
    if not args.case and not args.new_only:
        prior = [sys.executable, ratkin / "Tests/run_ix3.py", engine, ratkin, "--dotnet", sdk]
        failed = subprocess.run(prior).returncode != 0
    with tempfile.TemporaryDirectory(prefix="ix4-") as directory:
        temp = Path(directory)
        failed |= bool(replay(engine, ratkin, sdk, temp, [args.case] if args.case else CASES,
                              definitions=CASES, base=BASE))
        if not args.case:
            failed |= boundary_controls(engine, ratkin, sdk, temp)
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
