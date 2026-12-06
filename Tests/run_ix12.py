"""Replay R12 against R11, each isolated withdrawal, the individual fix and the selected pair."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case
from run_ix10 import git
from run_paired import verify

R11 = "4697ab7c2b2d38744c1254f833a8b706efd9550b"
ENGINE = "2b43948281b07983ee52903372e4c4730fdb5671"
CASES = {
    "number": Case("IX10NumberStep","9bd743f18e6862c363464ce068324353c1519d44",21,{
        "nine increases restore the exact saved intensity",
        "round trip to the floor clears the pending badge",
        "Apply after the floor round trip makes no second store or save",
        "subnormal survives reversing five button steps", "subnormal inverse gesture performs no writes",
        "small normal survives reversing five button steps", "small normal inverse gesture performs no writes",
        "stepping back to a typed draft preserves its pending one ULP",
        "the neighboring typed intensity is written exactly once",
        "a zero upper bound also restores the negative start exactly",
    },("--precision",)),
    "editor": Case("IX10NumberStep","3b3325666ab45c5523d871117928d257dba88ebf",18,{
        f"{value} {action}" for value in ("neighbor","subnormal","small normal")
        for action in ("commits an explicitly entered neighboring grid value","saves the entered value exactly once")
    } | {
        "selected field retyped as the short percentage commits a real one ULP",
        "the pending tooltip distinguishes the two neighboring values",
        "reselecting the first row and confirming preserves both pending edits",
    },("--editor",)),
    "poster": Case("OpeningViewport","16c8cb3405197aa50a2f90460faee9b92abf5e2f",38,{
        f"{fault} {surface} after reactivation closes 0 times"
        for fault in ("NoThread","NoHook","NoForeground") for surface in ("poster","first live frame")
    } | {
        "NoObserver preserves the window when no activation history is available",
        "SubclassRejected preserves the window when no activation history is available",
    },("poster-registration",)),
    "apply": Case("OpeningViewport","904f04737c24e8a2ced148a6fa2ead29657a0ac6",5,{
        "the peer receives all three Apply outcomes exactly once before the later release",
        "the first edit duplicate and second edit retain their revision status and snapshot order",
    },("apply-stall",)),
    "photo": Case("IX12PhotoFallback","955b051b3296468580fea2867775dbcf0b6243cc",10,{
        f"{source} unavailable {observation}"
        for source in ("figure","portrait")
        for observation in ("gives ownership to the available preview","draws through the selected source")
    } | {"missing recorded media leaves the native card without a false live owner"}),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine",type=Path)
    parser.add_argument("ratkin",type=Path)
    parser.add_argument("--case",choices=CASES)
    parser.add_argument("--desktop",action="store_true",help="also run the poster comparison with real Windows activation")
    parser.add_argument("--dotnet",default=os.environ.get("DOTNET","dotnet"))
    args = parser.parse_args()
    if args.desktop and (sys.platform!="win32" or args.case not in (None,"poster")):
        parser.error("--desktop requires the poster case and an interactive Windows desktop")
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("need the .NET 9 SDK")
    ratkin,engine = args.ratkin.resolve(),args.engine.resolve()
    head = git(ratkin,"rev-parse","HEAD").decode().strip()
    for repo,revision in ((ratkin,R11),(engine,ENGINE)):
        git(repo,"merge-base","--is-ancestor",revision,"HEAD")
        print(repo.name,git(repo,"rev-parse","HEAD").decode().strip(),flush=True)
    env = dict(os.environ,DOTNET=sdk,DOTNET_CLI_TELEMETRY_OPTOUT="1",PYTHONDONTWRITEBYTECODE="1",PYTHONUTF8="1")
    ok = True
    with tempfile.TemporaryDirectory(prefix="ix12-") as folder:
        work = Path(folder)
        src = work/"source"
        subprocess.run(["git","clone","--no-hardlinks","--no-checkout","--quiet",ratkin,src],check=True)
        for key in ([args.case] if args.case else CASES):
            case = CASES[key]
            git(src,"merge-base","--is-ancestor",case.fix,head)
            patch = git(src,"diff","--binary",case.fix+"^",case.fix,"--","Source")
            if not patch:
                raise ValueError("No production changes at "+case.fix)
            modes = [case.args]
            if args.desktop and key=="poster":
                modes.append(("poster-registration-desktop",))
            for options in modes:
                names = None
                for label,rev,red in (("R11",R11,True),("withdrawal",head,True),
                                      ("fix",case.fix,False),("candidate",head,False)):
                    git(src,"checkout","--quiet","--detach","--force",rev)
                    if label=="withdrawal":
                        subprocess.run(["git","-C",src,"apply","--index","--reverse","-"],input=patch,check=True)
                    command = [sys.executable,Path(__file__).parent.resolve()/case.suite/"run.py",src,*options]
                    good,names = verify(key,command,work,env,label+" "+rev[:10],red,case.count,case.red,names)
                    ok &= good
    return int(not ok)


if __name__=="__main__":
    sys.exit(main())
