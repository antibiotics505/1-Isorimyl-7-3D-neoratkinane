"""Run the emote scheduler against deterministic cue, camera and rendering inputs."""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory


def block(source, declaration):
    # These public methods are taken verbatim. No scheduler branch is reimplemented.
    start = source.index(declaration)
    cursor = source.index("{", start) + 1
    depth = 1
    while depth:
        token = source[cursor]
        if token == "{":
            depth += 1
        elif token == "}":
            depth -= 1
        cursor += 1
    return source[start:cursor]


def prepare(repo, revision, target):
    def source(name):
        path = f"Source/{name}.cs"
        if revision == "worktree":
            return (repo / path).read_text(encoding="utf-8")
        return subprocess.check_output(
            ["git", "-C", str(repo), "show", f"{revision}:{path}"], text=True, encoding="utf-8"
        )

    for name in ["EmoteBudget", "PopupVariants", "ReactionTable"]:
        (target / f"{name}.cs").write_text(source(name), encoding="utf-8")

    actor = source("RatkinEmotes")
    declarations = [
        "internal struct Tracker",
        "internal static int PhaseAt(",
        "internal static void StageRemovalRequest(",
        "internal static bool TakeRemovalRequest(",
        "static bool CanPresentRemoval(",
        "internal static void Draw(Pawn ",
    ]
    actor_body = "\n".join(block(actor, declaration) for declaration in declarations)
    (target / "Actor.cs").write_text(
        "using UnityEngine;\nusing Verse;\nusing RimWorld;\nnamespace RatkinFacePlaybackTest;\n"
        "static partial class RatkinEmotes {\n" + actor_body + "\n}\n",
        encoding="utf-8",
    )

    outcomes = source("PersonalOutcomes")
    declarations = ["internal const int", "internal enum Event", "static bool Social(Event ", "static bool Work(int "]
    parts = [line for line in outcomes.splitlines() if any(key in line for key in declarations)]
    parts.extend(block(outcomes, key) for key in ["internal struct RepeatTimes", "internal static void Present("])
    (target / "Outcome.cs").write_text(
        "namespace RatkinFacePlaybackTest;\nstatic class PersonalOutcomes {\n" + "\n".join(parts) + "\n}\n",
        encoding="utf-8",
    )


def main():
    here = Path(__file__).resolve().parent
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("revision", help="Ratkin commit SHA, or 'worktree' for the checked-out source")
    parser.add_argument("--repository", type=Path, default=here.parents[1])
    parser.add_argument("--dotnet", default="dotnet", help="path to the .NET 9 SDK executable")
    parser.add_argument("--ownership", action="store_true", help="run presentation slot lifetime checks")
    args = parser.parse_args()

    with TemporaryDirectory(prefix="ratkin-episode-") as directory:
        target = Path(directory)
        prepare(args.repository.resolve(), args.revision, target)
        for filename in ["Regression.csproj", "Stubs.cs"]:
            shutil.copyfile(here / filename, target / filename)
        shutil.copyfile(here / ("Ownership.cs" if args.ownership else "Proof.cs"), target / "Proof.cs")
        return subprocess.run([args.dotnet, "run", "--project", str(target / "Regression.csproj")]).returncode


if __name__ == "__main__":
    sys.exit(main())
