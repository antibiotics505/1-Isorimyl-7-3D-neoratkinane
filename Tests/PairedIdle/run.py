"""Build the Ratkin idle adapter against a separate assembly containing the shared V1 contract."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ratkin, shared = (Path(arg).resolve() for arg in sys.argv[1:])
shared_source = shared / "SharedCore" / "Source"
contracts = (shared_source / "BehaviorContractsV1.cs").read_text(encoding="utf-8")
declaration = next(line for line in contracts.splitlines() if line.startswith("namespace "))
start = contracts.index("public sealed class IdleMotionV1 {")
# Public contract types in this file close at column zero.
end = contracts.index("\n}", start) + 2
props = "<TargetFramework>net9.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>"

with tempfile.TemporaryDirectory(prefix="paired-idle-") as temp:
    engine = Path(temp) / "Shared"
    consumer = Path(temp) / "Ratkin"
    engine.mkdir()
    consumer.mkdir()
    shutil.copyfile(shared_source / "IdleMotion.cs", engine / "IdleMotion.cs")
    (engine / "IdleMotionV1.cs").write_text(declaration + "\n" + contracts[start:end] + "\n", encoding="utf-8")
    (engine / "Shared.csproj").write_text(
        f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{props}</PropertyGroup></Project>', encoding="utf-8"
    )
    shutil.copyfile(ratkin / "Source" / "ElasticIdle52.cs", consumer / "ElasticIdle52.cs")
    shutil.copyfile(Path(__file__).with_name("Program.cs"), consumer / "Program.cs")
    (consumer / "Ratkin.csproj").write_text(
        f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{props}<OutputType>Exe</OutputType></PropertyGroup>'
        '<ItemGroup><ProjectReference Include="../Shared/Shared.csproj"/></ItemGroup></Project>', encoding="utf-8"
    )
    result = subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(consumer)])
    sys.exit(result.returncode)
