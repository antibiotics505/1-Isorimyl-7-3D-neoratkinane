"""Replay long-save motion with the same frame inputs on the R10 and selected candidate pair."""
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

ENGINE_R10 = "4f2bcca9a9f2993eb7e8cab5639ac12ccb754150"
RATKIN_R10 = "befe9a7ce6cc0fbef44ac66e59904d7a770335c9"
TESTS = Path(__file__).resolve().parent


def checkout(repo, base, target):
    sha = subprocess.check_output(["git", "-C", repo, "rev-parse", "HEAD"], text=True).strip()
    subprocess.run(["git", "-C", repo, "merge-base", "--is-ancestor", base, sha], check=True)
    subprocess.run(["git", "clone", "--quiet", "--no-checkout", "--no-hardlinks", repo, target], check=True)
    return sha


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    cases = json.loads((TESTS/"IX11ElasticClock"/"controls.json").read_text(encoding="utf-8"))
    parser.add_argument("--case", choices=cases, help="select one independent replay")
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET","dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("need the .NET 9 SDK")
    env = dict(os.environ, DOTNET=sdk, DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONUTF8="1",
               PYTHONDONTWRITEBYTECODE="1", DOTNET_NOLOGO="1")
    with tempfile.TemporaryDirectory(prefix="ix11-") as folder:
        work = Path(folder)
        engine, ratkin = work/"engine", work/"ratkin"
        e_sha = checkout(args.engine.resolve(), ENGINE_R10, engine)
        r_sha = checkout(args.ratkin.resolve(), RATKIN_R10, ratkin)
        idle = work/"idle-fixture"
        subprocess.run(["git","-C",engine,"checkout","--detach","--quiet",e_sha],check=True)
        shutil.copytree(engine/"Tests"/"IdleMotion",idle)
        ok = True
        names = {}
        for label, e_rev, r_rev in (("R10", ENGINE_R10, RATKIN_R10), ("candidate", e_sha, r_sha)):
            for repo, rev in ((engine,e_rev),(ratkin,r_rev)):
                subprocess.run(["git","-C",repo,"checkout","--detach","--quiet",rev],check=True)
            print(f"{label} Stereoisomer {e_rev}  Ratkin {r_rev}",flush=True)
            for key, case in cases.items():
                if args.case and key != args.case:
                    continue
                if key == "idle":
                    command = [sdk,"run","--project",idle,"--artifacts-path",work/("artifacts-"+label),
                               f"-p:SourceRoot={engine}","-p:NuGetAudit=false","--","--long-save"]
                else:
                    command = [sys.executable, TESTS/case["suite"]/"run.py",ratkin]
                    if case.get("engine"):
                        command.append(engine)
                    command.extend(case.get("args",[]))
                success, names[key] = verify(key,command,work,env,label,label=="R10",
                                              case["checks"],set(case["red"]),names.get(key))
                ok &= success
        if args.case in (None,"idle"):
            legacy = work/"previous-engine"
            checkout(args.engine.resolve(),ENGINE_R10,legacy)
            subprocess.run(["git","-C",legacy,"checkout","--quiet","--detach",ENGINE_R10],check=True)
            subprocess.run(["git","-C",ratkin,"checkout","--quiet","--detach",RATKIN_R10],check=True)
            command = [sys.executable,TESTS/"PairedIdle"/"run.py",ratkin,legacy,"--replace-engine",engine]
            passed,_ = verify("idle V1 binary",command,work,env,"old caller + new engine",False,4,set())
            ok &= passed
        return int(not ok)


if __name__ == "__main__":
    sys.exit(main())
