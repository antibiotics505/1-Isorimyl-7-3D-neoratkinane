"""Replay UAT, isolated withdrawals and UAT-based fixes, with OS and gameplay boundary controls."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case
from run_ix9 import CASES as R9_CASES
from run_ix7 import CASES as R7_CASES
from run_paired import verify

UAT = "5126839fd92cb984569fc9a7d41723572f21e9ce"
ENGINE_UAT = "00096011a00ba23bb57d876812c9c96cce39c1aa"
NUMBER = "RK-SETTINGS-NUMERIC-STEP-ROUNDTRIP"
CASES = dict(R9_CASES)
CASES[NUMBER] = Case("IX10NumberStep","53d643b9d940523b30dd9c685cc28a595b130bbf",14,{
    "opposite clicks clear the pending badge",
    "returning to the saved value leaves Apply disabled",
    "opposite multi-click travel restores exact saved bits for 0.07",
})
PORTS = {
    NUMBER: CASES[NUMBER].fix,
    "RK-SETTINGS-POSTER-RELEASE": "83e9c129be77c92974342169ddf072cd037061eb",
    "RK-CARE-PATIENT-BED-POSE": "41e89c1adcc8a9ae4b51e563975dcb7a33dbe6d3",
    "RK-SETTINGS-INPUT-BACKPRESSURE-RELEASE": "46def674a8ca16b2a6d345ca065cc4cae78441c2",
}
# Later changes rely on these earlier product lines. Withdraw descendants in
# this disposable checkout before replaying the original withdrawal against HEAD.
DEPENDENTS = {
    NUMBER: ("3b3325666ab45c5523d871117928d257dba88ebf","9bd743f18e6862c363464ce068324353c1519d44"),
    "RK-SETTINGS-POSTER-RELEASE": ("16c8cb3405197aa50a2f90460faee9b92abf5e2f",),
    "RK-SETTINGS-INPUT-BACKPRESSURE-RELEASE": ("904f04737c24e8a2ced148a6fa2ead29657a0ac6",),
}
# Direct UAT predates the per-figure bed scope. Its negative set is different even
# though the number of failed hand-contact predicates is the same.
UAT_PATIENT = {
    action+" "+outcome for action in ("feeding","tending") for outcome in (
        "interrupted after preparing new bed uses native contact",
        "recorded root without takeover uses native contact",
        "rejects an identical root left by a previous pass",
        "nested interrupted pass uses native contact inside",
        "a nested successful draw preserves the outer root",
        "skipped provider withdraws contact",
    )
}


def git(repo,*args):
    return subprocess.check_output(["git","-C",str(repo),*args])


def boundary_controls(work, src, head, env, key, desktop):
    boundaries = []
    if key in (None,"RK-CARE-PATIENT-BED-POSE"):
        c = R7_CASES["RK-CARE-PATIENT-BED-POSE"]
        boundaries.append(("caregiver draws first",c.suite,(),c.count,c.red))
    if key in (None,"RK-SETTINGS-INPUT-BACKPRESSURE-RELEASE"):
        boundaries.append(("OS pipe client","OpeningViewport",("pipe-stall",),5,{
            "the pipe receives the owed key release exactly once before the next press",
            "the pipe receives the owed button release exactly once before the next press",
            "the client reads the two releases in their physical order",
        }))
    if desktop and key in (None,"RK-SETTINGS-POSTER-RELEASE"):
        boundaries.append(("Windows activation","OpeningViewport",("poster-desktop",),3,{
            "a native activation round trip leaves the live page open",
            "a native activation round trip leaves the poster open",
        }))
    ok = True
    for name,suite,options,count,red in boundaries:
        names = None
        for label,revision,negative in (("UAT",UAT,True),("candidate",head,False)):
            git(src,"checkout","--quiet","--detach","--force",revision)
            command = [sys.executable,Path(__file__).parent.resolve()/suite/"run.py",src,*options]
            passed,names = verify(name,command,work,env,label,negative,count,red,names)
            ok &= passed
    return ok


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine",type=Path)
    parser.add_argument("ratkin",type=Path)
    parser.add_argument("--dotnet",default=os.environ.get("DOTNET","dotnet"))
    parser.add_argument("--case",choices=PORTS)
    parser.add_argument("--desktop",action="store_true",help="also drive real activation on an interactive Windows desktop")
    args = parser.parse_args()
    if args.desktop and sys.platform!="win32":
        parser.error("--desktop requires an interactive Windows desktop")
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("need a .NET 9 SDK")
    engine,ratkin = args.engine.resolve(),args.ratkin.resolve()
    env = dict(os.environ,DOTNET=sdk,DOTNET_CLI_TELEMETRY_OPTOUT="1",PYTHONDONTWRITEBYTECODE="1",PYTHONUTF8="1")
    keys = [args.case] if args.case else list(PORTS)
    for repo,base in ((engine,ENGINE_UAT),(ratkin,UAT)):
        git(repo,"merge-base","--is-ancestor",base,"HEAD")
        print(repo.name,git(repo,"rev-parse","HEAD").decode().strip(),"from UAT",base,flush=True)
    head = git(ratkin,"rev-parse","HEAD").decode().strip()
    ok = True
    with tempfile.TemporaryDirectory(prefix="ix10-") as folder:
        work = Path(folder)
        src = work/"source"
        subprocess.run(["git","clone","--quiet","--no-hardlinks","--no-checkout",str(ratkin),str(src)],check=True)
        for key in keys:
            case,fix = CASES[key],PORTS[key]
            git(src,"merge-base","--is-ancestor",UAT,fix)
            git(src,"merge-base","--is-ancestor",fix,head)
            withdraw = [change for change in DEPENDENTS.get(key,())
                        if subprocess.run(["git","-C",src,"merge-base","--is-ancestor",change,head],
                                          stderr=subprocess.DEVNULL).returncode == 0]
            withdraw.append(fix)
            names = None
            for label,revision,red in (
                ("UAT "+UAT[:10],UAT,UAT_PATIENT if key=="RK-CARE-PATIENT-BED-POSE" else case.red),
                ("candidate without "+" and ".join(change[:10] for change in withdraw),head,case.red),
                ("ported fix "+fix[:10],fix,set()),
                ("candidate",head,set()),
            ):
                git(src,"checkout","--quiet","--detach","--force",revision)
                if label.startswith("candidate without "):
                    for change in withdraw:
                        patch = git(src,"diff","--no-ext-diff","--binary",change+"^",change,"--","Source")
                        if not patch:
                            raise ValueError("Missing product change at "+change)
                        subprocess.run(["git","-C",str(src),"apply","--index","--reverse","-"],input=patch,check=True)
                passed,names = verify(key,[sys.executable,Path(__file__).parent.resolve()/case.suite/"run.py",src,*case.args],
                                      work,env,label,bool(red),case.count,red,names)
                ok &= passed
        ok &= boundary_controls(work,src,head,env,args.case,args.desktop)
    return int(not ok)


if __name__=="__main__":
    sys.exit(main())
