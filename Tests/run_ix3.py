"""Replay the public IX round-three failures, individual fixes, and selected candidate."""
import argparse
from dataclasses import dataclass
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_paired import run as run_existing, verify

ENGINE = "a8b9f35f90e7c936c079893556ec5feecaaa5f1d"
BASE = "8823452c1d91fbbfda3466ede23c2abb6d6fadba"
TOOL_OFFER_FIX = "5493aea213ec0ca54aa1ce9f45cb65d1d291e8fa"


@dataclass(frozen=True)
class Case:
    suite: str
    fix: str
    count: int
    red: set[str]
    args: tuple = ()
    extra_control: str = ""
    paired: bool = False


CASES = {
    "RK-BED-PASS-PLACEMENT": Case("BedPass", "fbee068ece063b737fc129222e5bd42771811b1c", 18, {
        state + phrase for state in ("carried", "ground", "unassigned", "ineligible") for phrase in (
            " pass releases bed placement and cover", " pass releases sleeping head tilt",
            " pass ignores unrelated head measurements")}),
    "RK-WORK-TOOL-OFFER-PASS": Case("WorkToolPass", TOOL_OFFER_FIX, 10, {
        "new work offer can draw natively during its approach", "same-model host-only pass draws its native tool",
        "withdrawn daily offer cannot attach the previous model", "withdrawn daily offer clears the native suppression"}),
    "RK-LOOSE-WORN-FLAT-AXIS": Case("LooseGarmentGeometry", "9a4c2c460caddf114275f36e8154fbac3ab4a38a", 13, {
        name.format(axis) for axis in "XYZ" for name in (
            "dropped worn plane {} keeps its two fitted extents", "reloaded plane {} has finite carry contacts on first query")}),
    "RK-WORK-TOOL-SOURCE-REBIND": Case("WorkToolPass", "5cd73cf5a1e78885882c64e9936677de870a80bd", 5, {
        "committed attachment uses the newly offered model instance", "new source invalidates shaft geometry solved for its predecessor"},
        args=("--rebind",), extra_control=TOOL_OFFER_FIX),
    "RK-EMOTE-COMPOSITE-REPAINT": Case("EmoteCompositeRefresh", "a88b640821f9f51fd188a91d04a0499f40de6571", 13, {
        "same frame replacement paints the new owner at its own anchor", "same owner phase and pose change paints the new request",
        "unavailable replacement artwork never presents or acknowledges predecessor", "later available artwork can recover on the same frame",
        "one changed request rerenders only its own target", "camera movement between repaints moves the same accepted artwork",
        "newly captured occluder is submitted before the same frame repeats"}),
}


def replay(engine, ratkin, sdk, work, cases, *, definitions=CASES, base=BASE):
    # These fixtures exercise Ratkin source. Keep the engine companion available for the paired run.
    subprocess.run(["git", "-C", engine, "cat-file", "-e", ENGINE + "^{commit}"], check=True)
    historical = work / "historical"
    subprocess.run(["git", "clone", "--quiet", "--no-hardlinks", "--no-checkout", ratkin, historical], check=True)
    historical_engine = work / "historical-engine"
    if any(definitions[key].paired for key in cases):
        subprocess.run(["git", "clone", "--quiet", "--no-hardlinks", "--no-checkout", engine, historical_engine], check=True)
        subprocess.run(["git", "-C", historical_engine, "checkout", "--quiet", "--detach", ENGINE], check=True)
    env = dict(os.environ, DOTNET=sdk, PYTHONDONTWRITEBYTECODE="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    failures = 0
    for key in cases:
        case = definitions[key]
        checks = [(base, True), (case.fix, False), (None, False)]
        if case.extra_control:
            checks.insert(1, (case.extra_control, True))
        names = None
        for revision, baseline in checks:
            source = ratkin
            if revision is not None:
                subprocess.run(["git", "-C", historical, "checkout", "--quiet", "--detach", revision], check=True)
                source = historical
            command = [sys.executable, ratkin / "Tests" / case.suite / "run.py", source, *case.args]
            if case.paired:
                command.append(historical_engine if revision else engine)
            passed, names = verify(key, command, work, env, revision[:10] if revision else "candidate",
                                   baseline, case.count, case.red, names)
            failures += int(not passed)
    if not failures:
        print(f"Verified {len(cases)} root controls, {sum(len(definitions[k].red) for k in cases)} named baseline failures "
              f"and {sum(definitions[k].count for k in cases)} passing candidate checks.", flush=True)
    return int(bool(failures))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    parser.add_argument("--case", choices=CASES, help="run one new root with its pinned controls")
    parser.add_argument("--new-only", action="store_true", help="skip the previous paired suite")
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    with tempfile.TemporaryDirectory(prefix="ix-runtime-") as temp:
        work = Path(temp)
        prior = 0 if args.case or args.new_only else run_existing(engine, ratkin, sdk, work)
        current = replay(engine, ratkin, sdk, work, [args.case] if args.case else CASES)
        return int(bool(prior or current))


if __name__ == "__main__":
    sys.exit(main())
