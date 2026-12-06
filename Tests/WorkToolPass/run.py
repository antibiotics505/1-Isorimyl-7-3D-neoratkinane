"""Drive the two work tool adapters from one native offer to the final native draw."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
source = (Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]) / "Source"
work = (source / "WorkToolHands.cs").read_text(encoding="utf-8")
daily = (source / "DailyHands.cs").read_text(encoding="utf-8")


def block(code, declaration):
    start = code.index(declaration)
    first = code.index("{", start)
    depth = 0
    for end in range(first, len(code)):
        depth += (code[end] == "{") - (code[end] == "}")
        if depth == 0:
            return code[start:end + 1]
    raise ValueError(declaration)


def line(code, declaration):
    return next(row.strip() for row in code.splitlines() if declaration in row)


# Compute no new grip geometry here. Feed the normal offer, completion and
# fallback decisions the host's resolved matrix and simulated hand weight.
tool_handle = block(daily,"static ModelHandle ToolHandle(") if "static ModelHandle ToolHandle(" in daily else ""
daily_gate = (line(daily, "var dailyTool=") + "\n" if tool_handle else "") + line(daily, "if(tool&&")
daily_attach = block(daily[daily.index("s.DrawnFrame=Time.frameCount;"):], "if(s.Weight>=1")
work_attach = block(work, "if(grip.Weight>=1){\n    // Standing body")
apply = block(work,"internal static bool Apply(")
gate = apply[apply.index("{")+1:apply.index("  // Keep the native tool")].replace("return false;", "return;")
new_pass = block(daily, "internal static void BeginToolPass(") if "internal static void BeginToolPass(" in daily else ""
replaced = line(daily,"internal static bool ReplacedTool(") if "internal static bool ReplacedTool(" in daily else ""
parts = """
using System.Runtime.CompilerServices;
static partial class DailyHands {
""" + "\n".join([block(daily,"internal static void NativeOffer("), new_pass, tool_handle,
                replaced]) + """
    internal static void Attach(Pawn p,FigureFrame f,float weight){
        var s=states.GetOrCreateValue(p);
        s.Weight=weight;
        bool tool=true;
        Matrix4x4 matrix=default;
        """ + daily_gate + "\n" + line(daily,"s.DrawnFrame=Time.frameCount;") + "\n" + daily_attach + """
        }
    }
}
static partial class WorkToolHands {
""" + "\n".join([block(work,"internal enum Action"), block(work,"sealed class Grip"),
                block(work,"static bool Observe("), block(work,"static void NativeTool(")]) + """
    internal static void Attach(FigureFrame frame,float weight){
        """ + gate + """
        if(!active)return;
        grip.Weight=weight;
        Matrix4x4 pose=default;
        """ + work_attach + """
    }
}
"""
scope = block(work, "static void EnterDraw(") if "static void EnterDraw(" in work else ""
if scope:
    assert "nameof(EnterDraw)" in work and "nameof(LeaveDraw)" in work
    lifecycle = work[work.index(" struct DrawPass {"):work.index(" static readonly ConditionalWeakTable<Pawn,Grip>")]
    parts += "\nstatic partial class WorkToolHands {\n" + lifecycle + "\n}\n"
parts += "static partial class WorkToolHands { public static void Draw(Pawn p,System.Action body) {" + (
    "EnterDraw(p,out var scope);try{body();}finally{LeaveDraw(scope);}" if scope else "body();") + "} }"
timed = "--long-save" in sys.argv[2:]
if timed:
    # Use the production weight integration and attachment gate. The host supplies
    # the already resolved shaft pose exactly as in the non-timed lifecycle cases.
    timing = apply[apply.index("{")+1:apply.index("  if(active){")]
    parts += "static partial class WorkToolHands {\n" + line(work,"internal static float WeightForReview(") + """
        internal static bool Advance(FigureFrame frame,bool handsBusy=false) {
            """+timing+"""
            if(active) {
                Matrix4x4 pose=default;
                """+work_attach+"""
            }
            return true;
        }
    }"""
with tempfile.TemporaryDirectory(prefix="ratkin-work-tool-pass-") as temp:
    out = Path(temp)
    (out/"Production.cs").write_text(parts, encoding="utf-8")
    if timed:
        # WorkToolPass predates namespaces in its host doubles.
        clock = (source/"BodyPartMotion.Clock.cs").read_text(encoding="utf-8")
        clock = clock.replace("using UnityEngine;", "").replace("using Verse;", "").replace("namespace RatkinFacePlaybackTest;", "")
        (out/"Clock.cs").write_text(clock,encoding="utf-8")
    for filename in ("Host.cs","LongSave.cs" if timed else "Program.cs"):
        shutil.copyfile(here/filename,out/filename)
    shutil.copyfile(here.parent/"DailyHands/test.csproj",out/"Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",temp,"--",*sys.argv[2:]]).returncode)
