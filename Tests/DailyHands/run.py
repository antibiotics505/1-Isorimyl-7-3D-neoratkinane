"""Run the checkout's Apply, hand transition and hold consumers with controlled host inputs."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
source = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parent.parent
with tempfile.TemporaryDirectory() as temp:
    subprocess.run([sys.executable, str(here/'compile.py'), str(source), temp], check=True)
    for name in ('Fixture.cs','HandDrawFixture.cs','DrawCases.cs','Program.cs','test.csproj'):
        shutil.copy(here/name, temp)
    sys.exit(subprocess.run([os.environ.get('DOTNET', 'dotnet'), 'run', '--project', temp, '-p:NuGetAudit=false']).returncode)
