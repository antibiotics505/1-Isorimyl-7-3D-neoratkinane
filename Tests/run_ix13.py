"""Replay each R13 change against the public R12 pair, an isolated withdrawal and the exact fix."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_paired import verify

TESTS = Path(__file__).resolve().parent
R12 = ("2b43948281b07983ee52903372e4c4730fdb5671", "1ce2206ed05541f8bb63f90bbf76f1929bb825d9")


def git(repo, *args, input=None):
    return subprocess.check_output(["git", "-C", repo, *args], input=input)


def main():
    cases = json.loads((TESTS / "IX13Controls.json").read_text(encoding="utf-8"))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--case", choices=cases)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("need the .NET 9 SDK")
    env = dict(os.environ, DOTNET=sdk, DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONUTF8="1",
               PYTHONDONTWRITEBYTECODE="1", DOTNET_NOLOGO="1")
    selected = (args.engine.resolve(), args.ratkin.resolve())
    heads = tuple(git(repo, "rev-parse", "HEAD").decode().strip() for repo in selected)
    with tempfile.TemporaryDirectory(prefix="ix13-") as directory:
        work = Path(directory)
        checkouts = (work / "engine", work / "ratkin")
        for repo, dest, ancestor in zip(selected, checkouts, R12):
            git(repo, "merge-base", "--is-ancestor", ancestor, "HEAD")
            subprocess.run(["git", "clone", "--quiet", "--no-checkout", "--no-hardlinks", repo, dest], check=True)
        ok = True
        for key in [args.case] if args.case else cases:
            case = cases[key]
            fixes = (case.get("engineFix"), case["ratkinFix"])
            fixed_pair = (case.get("pairedEngine", fixes[0] or R12[0]), fixes[1])
            names = None
            comparisons = [("R12", R12, case["red"]), ("withdrawal", heads, case["red"])]
            if "engineOnlyRed" in case:
                comparisons.append(("shared fix with R12 adapter", (fixes[0], R12[1]), case["engineOnlyRed"]))
            comparisons.extend([("fix", fixed_pair, []), ("candidate", heads, [])])
            for mode, pair, expected_failures in comparisons:
                for dest, rev, fix in zip(checkouts, pair, fixes):
                    git(dest, "checkout", "--quiet", "--force", "--detach", rev)
                    if fix and mode == "withdrawal":
                        git(dest, "merge-base", "--is-ancestor", fix, rev)
                        src = "SharedCore/Source" if dest == checkouts[0] else "Source"
                        patch = git(dest, "diff", "--binary", fix+"^", fix, "--", src)
                        if not patch:
                            raise ValueError(f"No product diff at {fix} in {src}")
                        git(dest, "apply", "--reverse", "--index", "-", input=patch)
                command = [sys.executable, TESTS / case["suite"] / "run.py", checkouts[1]]
                if case.get("usesEngine"):
                    command.append(checkouts[0])
                command.extend(case["args"])
                label = mode + " " + " / ".join(pair)
                passed, names = verify(key, command, work, env, label, bool(expected_failures),
                                       case["checks"], set(expected_failures), names)
                ok &= passed
        return int(not ok)


if __name__ == "__main__":
    sys.exit(main())
