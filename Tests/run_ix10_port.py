"""Run historical controls for the runtime paths transplanted onto the new UAT pair."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
import run_ix3
import run_ix4
import run_ix5
import run_paired

STAGES = ("paired", "3", "4", "5", "6", "7", "8", "9")
# These products belong to the UAT apparel, shared mount or emote implementations.
# Their original positive results can be replayed at the R9 pair on the old branch.
EXCLUDED = {"ApparelLayers", "MountComposition", "LooseGarmentGeometry", "SharedBodyApparel",
            "EmoteEpisodes", "EmoteOwnership", "EmoteCompositeRefresh", "IX4Labels", "OptionalOverlay"}


def stage(number, engine, ratkin, sdk, work):
    if number == "paired":
        initial = {k: v for k, v in run_paired.UAT_EXPECTED.items() if k not in EXCLUDED}
        followups = {k: v for k, v in run_paired.FOLLOWUP_EXPECTED.items() if k not in EXCLUDED}
        return run_paired.run(engine, ratkin, sdk, work, initial=initial, followups=followups)
    earlier = {"3": run_ix3, "4": run_ix4, "5": run_ix5}
    if number in earlier:
        module = earlier[number]
        cases = {k: v for k, v in module.CASES.items() if v.suite not in EXCLUDED}
        failed = run_ix3.replay(engine, ratkin, sdk, work, cases, definitions=cases, base=module.BASE)
        if number == "4":
            failed |= run_ix4.boundary_controls(engine, ratkin, sdk, work)
        return failed
    return subprocess.run([sys.executable, ratkin / f"Tests/run_ix{number}.py", engine, ratkin,
                           "--dotnet", sdk, "--new-only"]).returncode


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--stage", choices=STAGES)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    # Full clones normally contain both branches. A single-branch clone must fetch the
    # original candidate branch for each package to compare its pinned historical controls.
    for repo, revision in ((engine, run_ix3.ENGINE), (ratkin, "60dc15e92170c8426f6b39903debec2e77b6dbc3")):
        if subprocess.run(["git", "-C", repo, "cat-file", "-e", revision+"^{commit}"], stderr=subprocess.DEVNULL).returncode:
            parser.error(f"in {repo}, first run git fetch origin fix/runtime-architecture-regressions")
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    failed = False
    for number in (args.stage,) if args.stage else STAGES:
        with tempfile.TemporaryDirectory(prefix="ix10-port-") as temp:
            failed |= bool(stage(number, engine, ratkin, sdk, Path(temp)))
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
