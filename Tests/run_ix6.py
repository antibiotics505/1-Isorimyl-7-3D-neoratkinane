"""Replay sixth-round IX regressions on the incoming pair, their fixes and the selected candidate."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from run_ix3 import Case, replay
from run_paired import verify

BASE = "02287b47beb2eea22b5ed95d0d551227d27da9b7"
SURFACE_FIX = "9a15a6d5c9258ad528e12d1ee1e0fdf0bf12a0c2"
SCOPE_FIX = "5f540fd7980e555242097bb657de73db4f469d4a"
PART_FIX = "41f014b28ec62b4269fa03a961643bdaca84e9c9"
POSE_FIX = "071981588ab9f015dc44071964804890feb5a126"
EVENT_FIX = "3267defa7344c1b8ab1bceaa7263d23cceb845f5"
MILESTONE = "269550076974a8e065cdf6ea63192879da278306"
FX_HISTORY_FIX = "2427caecbb5d3d37b9e1e9f18da7f336ac6db4c6"
FX_MESH_FIX = "241d8ffab583e74831bf3d3d6da82fcc0cfe2446"
CASES = {
    "RK-CARRY-CANCELLED-PICKUP-REACH": Case("IX5CarryGeometry", "96298ed024155557495713cbcc453d6101f07bac", 13, {
        source+" "+outcome for source in ("job replaced", "target despawned") for outcome in (
            "cancelled paused approach releases its hand positions", "replacement receives its physical grip on the same tick",
            "repeated paused draw keeps the new grip")
    }, args=("--reach",)),
    "RK-EQUIPMENT-SCENE-SURFACE-WITNESS": Case("IX6SurfaceReceipt", SURFACE_FIX, 6, {
        "SkipOriginal missing main keeps native aim", "ForeignNested missing main keeps native aim",
    }),
    "RK-EQUIPMENT-FIGURE-TAKEOVER": Case("IX4Nested", SCOPE_FIX, 26, {
        route+" "+outcome for route in ("legacy","modern") for outcome in (
            "same pawn skipped body keeps native item", "outer regains its own item after declined inner fault",
            "declined outer cannot borrow accepted inner")
    } | {
        "modern skipped body makes no authored submission",
        "suspended capture cannot suppress an unowned inner item",
        "inner owner cannot borrow a suspended equipment capture",
        "outer native fallback slab recovers its own captured palm",
        "outer palm survives a capture that starts and ends before its capture",
    }, args=("--scope",), extra_control="e9bc6112973b1e9bac263e3da5598e4639420bf8"),
    "RK-EQUIPMENT-PART-SUBMISSION-RECEIPT": Case("IX6SurfaceReceipt", PART_FIX, 13, {
        "partial visible material set retains native main",
        "legacy route keeps native when the main was dropped",
        "legacy route keeps the combined native draw if the visible sheath was dropped",
        "carried reload prop stays native if only the weapon and sheath drew",
        "prior main receipt cannot hide a rejected carried prop",
        "legacy replacement failure returns control to the native caller",
        "carried replacement failure returns control to the native caller",
    }, args=("--parts",), extra_control=SURFACE_FIX),
    "RK-EQUIPMENT-POSE-FIGURE-ROOT": Case("IX4EquipmentRoot", POSE_FIX, 46, {
        prefix+" "+check for prefix in ("local pose resumed outer","world aim translated and turned inner")
        for check in ("socket uses this pass point and axis", "stowed attachment keeps the native body basis",
                      "submits the mesh at this pass contact", "reported muzzle uses this pass tip",
                      "visible flash cards use this pass tip and axis")
    } | {
        "local pose rejected inner cannot read an outer socket",
        "world aim rejected inner cannot read an outer socket",
        "world aim translated and turned inner hand follows this pass contact",
        "return restores the original item and its sampled coordinates without another solve",
        "paused translated and turned inner slash renders both historical blade contacts in this pass",
        "paused translated and turned inner distortion pivots its enlarged arc at this pass blade",
    }, args=("--pass",), extra_control=SCOPE_FIX),
    "RK-EQUIPMENT-EVENT-SUBMISSION": Case("IX6EquipmentEvents", EVENT_FIX, 28, {
        "body approval without any submitted weapon retains native flash",
        "rejected main surface publishes no muzzle",
        "rejected main surface emits no visible effects",
        "rejected main surface retains native flash",
        "rejected separate muzzle surface publishes no muzzle",
        "rejected separate muzzle surface retains native flash",
        "between draws a rejected socket cannot supply its coordinates",
        "successful main and socket report once",
        "moving maps invalidates the preceding flash",
        "completed outer pass publishes its submitted socket",
        "faulted outer figure cannot claim the next shot",
        "missing loaded mesh retains native flying appearance",
        "subsequent failed main cannot replace native projectile scale",
        "inner rejected socket does not publish an outer or sampled socket",
        "outer accepted socket resumes after inner rejection",
        "later failed attempt retires the earlier socket of this pass",
        "later failed attempt returns its flash to the host",
        "caught surface exception retires the earlier socket of this pass",
        "completed pass cannot publish an earlier superseded attempt",
    }),
    "RK-PROJECTILE-LAUNCH-APPEARANCE-RETRY": Case("IX6EquipmentEvents", "dce6410b6823f968c216bc8bbe3f58caec3d73e5", 9, {
        "a later drawn weapon does not adopt the earlier native projectile",
        "second valid launch cannot rebind the first projectile",
        "live projectile launched in the native view keeps that appearance after switching to 3D",
    }, args=("--launch",), extra_control=EVENT_FIX),
    "RK-COMBAT-MOTION-NESTED-HISTORY": Case("IX6CombatHistory", "6db8cd3a334bf940a02f85530c789e02b988df57", 8, {
        "hidden nested look at same actor preserves next outer recoil",
        "temporary nested item preserves next outer recoil",
        "temporary nested hand placement preserves outer release easing",
    }, extra_control=EVENT_FIX),
    "RK-COMBAT-EFFECT-NESTED-HISTORY": Case("IX4EquipmentRoot", FX_HISTORY_FIX, 23, {
        state+" "+outcome for state in ("another item","not held") for outcome in (
            "resumed outer still displays its flash", "resumed outer still displays its swept ribbon",
            "existing sweep is visible while fading")
    }, args=("--fx-history",), extra_control=MILESTONE),
    "RK-COMBAT-RIBBON-QUEUED-MESH": Case("IX4EquipmentRoot", FX_MESH_FIX, 16, {
        route+" queued mesh preserves positions UV and per-vertex colours" for route in ("nested","second top-level")
    }, args=("--fx-mesh",), extra_control=FX_HISTORY_FIX),
}


def events_after_placement(ratkin, sdk, work):
    key = "RK-EQUIPMENT-EVENT-SUBMISSION"
    case = CASES[key]
    # The placement fix already restores these two outer socket observations.
    remaining = case.red - {
        "outer accepted socket resumes after inner rejection",
        "completed outer pass publishes its submitted socket",
    }
    source = work / "historical"
    subprocess.run(["git", "-C", source, "checkout", "--quiet", "--detach", POSE_FIX], check=True)
    command = [sys.executable, ratkin / "Tests" / case.suite / "run.py", source]
    passed, _ = verify(key, command, work, dict(os.environ, DOTNET=sdk), POSE_FIX[:10],
                       True, case.count, remaining)
    return passed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("ratkin", type=Path)
    parser.add_argument("--case", choices=CASES, help="replay one root and its controls")
    parser.add_argument("--new-only", action="store_true", help="skip rounds one through five")
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    sdk = shutil.which(args.dotnet)
    if not sdk:
        parser.error("missing .NET 9 SDK executable")
    engine, ratkin = args.engine.resolve(), args.ratkin.resolve()
    os.environ.update(PYTHONUTF8="1", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONDONTWRITEBYTECODE="1")
    previous = False
    if not args.case and not args.new_only:
        previous = subprocess.run([sys.executable, ratkin / "Tests/run_ix5.py", engine, ratkin, "--dotnet", sdk]).returncode != 0
    with tempfile.TemporaryDirectory(prefix="ix6-") as temp:
        current = replay(engine, ratkin, sdk, Path(temp), [args.case] if args.case else CASES,
                         definitions=CASES, base=BASE)
        if args.case in (None, "RK-EQUIPMENT-EVENT-SUBMISSION"):
            current |= not events_after_placement(ratkin, sdk, Path(temp))
    return int(previous or current)


if __name__ == "__main__":
    sys.exit(main())
