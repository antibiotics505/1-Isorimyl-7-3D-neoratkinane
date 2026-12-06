"""Build the Ratkin idle adapter against a separate assembly containing the shared V1 contract."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("ratkin",type=Path)
parser.add_argument("shared",type=Path)
parser.add_argument("--replace-engine",type=Path,help="load this V1 assembly into the already-built consumer")
args = parser.parse_args()
ratkin = args.ratkin.resolve()
sdk = os.environ.get("DOTNET","dotnet")


def write_engine(repo, output):
    sources = repo / "SharedCore" / "Source"
    contracts = (sources / "BehaviorContractsV1.cs").read_text(encoding="utf-8")
    namespace = next(line for line in contracts.splitlines() if line.startswith("namespace "))
    start = contracts.index("public sealed class IdleMotionV1 {")
    end = contracts.index("\n}", start) + 2
    shutil.copyfile(sources/"IdleMotion.cs", output/"IdleMotion.cs")
    (output/"IdleMotionV1.cs").write_text(namespace+"\n"+contracts[start:end]+"\n",encoding="utf-8")


props = "<TargetFramework>net9.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>"

with tempfile.TemporaryDirectory(prefix="paired-idle-") as temp:
    engine = Path(temp) / "Shared"
    consumer = Path(temp) / "Ratkin"
    engine.mkdir()
    consumer.mkdir()
    write_engine(args.shared.resolve(),engine)
    (engine / "Shared.csproj").write_text(
        f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{props}</PropertyGroup></Project>', encoding="utf-8"
    )
    shutil.copyfile(ratkin / "Source" / "ElasticIdle52.cs", consumer / "ElasticIdle52.cs")
    shutil.copyfile(Path(__file__).with_name("Program.cs"), consumer / "Program.cs")
    (consumer / "Ratkin.csproj").write_text(
        f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{props}<OutputType>Exe</OutputType></PropertyGroup>'
        '<ItemGroup><ProjectReference Include="../Shared/Shared.csproj"/></ItemGroup></Project>', encoding="utf-8"
    )
    if args.replace_engine:
        deploy = Path(temp)/"old-consumer"
        replacement = Path(temp)/"new-engine"
        subprocess.run([sdk,"build",consumer/"Ratkin.csproj","-o",deploy],check=True)
        write_engine(args.replace_engine.resolve(),engine)
        subprocess.run([sdk,"build",engine/"Shared.csproj","--no-incremental","-o",replacement],check=True)
        shutil.copyfile(replacement/"Shared.dll", deploy/"Shared.dll")
        command = [sdk,deploy/"Ratkin.dll"]
    else:
        command = [sdk,"run","--project",consumer]
    sys.exit(subprocess.run(command).returncode)
