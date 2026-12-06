"""Run the paired public UAT negative controls and both candidates. Requires git, Python 3 and .NET 9."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

ENGINE_UAT = "fdf4a97b6d4ebdb55750febb2e572f7ccc9a2b70"
RATKIN_UAT = "28897972895844a982899e5947fd648567548b44"

# The count detects omitted passing controls. Named failures keep the comparison
# stable if a fixture reorders its assertions.
UAT_EXPECTED = {
    "PairedIdle": (4, {"adapter reports the same-time quiet edge and scheduled gap",
                       "adapter reports the same-time cancellation and disarmed schedule"}),
    "ReloadHandoff": (7, {"active reload routes to equipment grips despite residual daily event"}),
    "VefMenuLanguage": (7, {"new menu translates both parts in current language"}),
    "IdleMotion": (13, {
        "active actor starts without an idle pulse scheduled",
        "same-time stop schedules the first quiet pulse",
        "same-time cancellation disarms the schedule",
        "activity changes without advancing or snapping a live pose",
        "fade starts at the observed cancellation",
        "fade finishes on schedule without another pulse",
        "ineligible redraw clears a pending pulse",
        "repeated activity edge preserves both partially faded channels",
        "repeated cancellation keeps the original fade deadline",
    }),
    "MotionClock": (11, {
        "pause preserves the live body pose and reset count",
        "paused redraws preserve the last fraction",
        "first resumed draw excludes all observed pause time",
        "interpolation continues from the held fraction",
        "another game at the same tick starts at fraction zero",
    }),
    "DailyHands": (30, {
        "same-frame replacement cannot consume old anchor",
        "released item cannot claim",
        "same-driver toil change invalidates hold",
        "replacement driver invalidates hold",
        "second draw without an action withdraws old hold",
        "Read first draw publishes the actual hands",
        "Read anchor follows a partially blended pose",
        "Read paused cancellation releases the pose",
        "Offer first draw publishes the actual hands",
        "Offer anchor follows a partially blended pose",
        "Offer paused cancellation releases the pose",
        "committed passenger has both support hands on the first draw",
        "visible then body-hidden pass withdraws the same-frame hold",
        "figure early return withdraws the same-frame hold",
        "one-side prop (left support), absent support withdraws hold",
        "one-side prop (right support), absent support withdraws hold",
        "Read withdraws hold when skin left is missing",
        "Read withdraws hold when skin right is missing",
        "Rescue withdraws hold when skin left is missing",
        "Rescue withdraws hold when skin right is missing",
        "partial mesh submission failure withdraws hold until a full retry",
    }),
    "AbilityHandoff": (10, {"new owner, same tick, empty cooldown", "old owner after new cast"}),
    "EmoteEpisodes": (10, {
        "same tick admission", "same tick rejection", "same tick serious injury replacement",
        "same reason new paired job may claim a freed slot",
    }),
    "ApparelLayers": (7, {"occupancy-only layerless garment loads and sorts at 0"}),
    "MountComposition": (4, {"same-area peers", "mixed clearance registry ids in one area observe peers"}),
}


def export_sources(repo, revision, files, dest):
    for file in files:
        path = dest / file
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(subprocess.check_output(["git", "-C", str(repo), "show", f"{revision}:{file}"]))

def assertions(suite, output):
    if suite != "MountComposition":
        return [(name.split(": ", 1)[0], status == "PASS")
                for status, name in re.findall(r"^(PASS|FAIL) (.+)$", output, re.M)]
    # MountComposition reports its four measured predicates directly.
    results = []
    for line in output.splitlines():
        first = "placed 3, clearance True,True,True, same/same/different area neighbour counts "
        if line in (first + "0,0,0", first + "0,1,0"):
            results.append(("same-area peers", line.endswith("0,1,0")))
        else:
            match = re.fullmatch(r"(.+)=(True|False)", line)
            if match:
                results.append((match[1], match[2] == "True"))
    return results

def run(engine, ratkin, dotnet, work):
    base_engine, base_ratkin = work / "uat-engine", work / "uat-ratkin"
    export_sources(engine, ENGINE_UAT, ["SharedCore/Source/IdleMotion.cs", "SharedCore/Source/BehaviorContractsV1.cs", "SharedCore/Source/ApparelRuntime.cs"], base_engine)
    export_sources(ratkin, RATKIN_UAT,
                   ["Source/" + file + ".cs" for file in (
                        "DailyHands", "HandMotion", "HandPoses", "Playback", "ElasticIdle52", "WeaponReload59", "WeaponSpecialAnimations59", "SettingsEntryRoute", "WeaponStances59", "BaseGarment59",
                        "EquipmentMountSlots59", "EquipmentMountClearance59", "EquipmentMountComposition59")],
                   base_ratkin)
    env = {**os.environ, "DOTNET": dotnet, "DOTNET_NOLOGO": "1", "PYTHONUTF8": "1",
           "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "PYTHONDONTWRITEBYTECODE": "1",
           "DOTNET_CLI_UI_LANGUAGE": "en-US", "DOTNET_CLI_CONTEXT_ANSI_PASS_THRU": "false",
           "TERM": "dumb"}
    histories = {}
    failures = 0
    for suite, (count, uat_failures) in UAT_EXPECTED.items():
        tests = (engine if suite == "IdleMotion" else ratkin) / "Tests" / suite
        for baseline in (True, False):
            mode = "UAT" if baseline else "candidate"
            e, r = (base_engine, base_ratkin) if baseline else (engine, ratkin)
            if suite == "MotionClock" and baseline:
                command = [sys.executable, tests / "uat_control.py"]
            elif suite in ("IdleMotion", "MotionClock", "MountComposition"):
                project = tests / (suite + ".csproj")
                prop = "Ratkin" if suite == "MountComposition" else "SourceRoot"
                origin = e if suite == "IdleMotion" else r
                command = [dotnet, "run", "--project", project, f"-p:{prop}={origin}",
                           "--artifacts-path", work / "build" / suite / mode]
            elif suite == "VefMenuLanguage":
                command = [dotnet, "run", "--project", tests / "VefMenuLanguage.csproj",
                           f"-p:SettingsRouteSource={r / 'Source' / 'SettingsEntryRoute.cs'}",
                           "--artifacts-path", work / "build" / suite / mode]
            elif suite == "EmoteEpisodes":
                command = [sys.executable, tests / "run.py", RATKIN_UAT if baseline else "worktree",
                           "--repository", ratkin, "--dotnet", dotnet]
            else:
                command = [sys.executable, tests / "run.py", r]
                if suite in ("ApparelLayers", "PairedIdle"):
                    command.append(e)
            result = subprocess.run(command, cwd=work, env=env, stdout=subprocess.PIPE,
                                    stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
            # .NET sometimes writes terminal progress OSC sequences even when stdout is piped.
            clean = re.sub(r"\x1b\][^\x07]*?\x07|\x1b\[[0-?]*[ -/]*[@-~]|\x1b\][^\x1b]*?\x1b\\", "", result.stdout)
            checks = assertions(suite, clean)
            names = [name for name, _ in checks]
            failed = {name for name, passed in checks if not passed}
            expected_code = 1 if baseline else 0
            expected_failures = uat_failures if baseline else set()
            valid = (len(checks) == count and len(set(names)) == count
                     and failed == expected_failures and result.returncode == expected_code)
            if baseline:
                histories[suite] = set(names)
            else:
                valid = valid and histories[suite] == set(names)
            print(f"{suite} {mode}: {len(checks) - len(failed)}/{len(checks)} passed, "
                  f"{len(failed)} failed, exit {result.returncode}", flush=True)
            if not valid:
                print(f"Expected {count} checks, exit {expected_code}, "
                      f"failed names {sorted(expected_failures)}\n{clean}", flush=True)
                failures += 1
    if not failures:
        total = sum(count for count, _ in UAT_EXPECTED.values())
        regressions = sum(len(names) for _, names in UAT_EXPECTED.values())
        print(f"Verified {regressions} named UAT failures and {total}/{total} passing candidate assertions.")
    return int(bool(failures))

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stereoisomer", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"), help="SDK executable path")
    args = parser.parse_args()
    dotnet = shutil.which(args.dotnet)
    if dotnet is None:
        parser.error(f".NET SDK executable not found: {args.dotnet}")
    with tempfile.TemporaryDirectory(prefix="paired-runtime-") as work:
        return run(args.stereoisomer.resolve(), args.ratkin.resolve(), str(Path(dotnet).resolve()), Path(work))

if __name__ == "__main__":
    sys.exit(main())
