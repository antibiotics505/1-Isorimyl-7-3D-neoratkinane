"""Build the checkout's managed action and handoff methods against a small host fixture."""
import pathlib
import sys

source = pathlib.Path(sys.argv[1]) / 'Source'
out = pathlib.Path(sys.argv[2])
out.mkdir(exist_ok=True, parents=True)
daily = (source/'DailyHands.cs').read_text()
motion = (source/'HandMotion.cs').read_text()
poses = (source/'HandPoses.cs').read_text()
playback = (source/'Playback.cs').read_text()

def block(code, signature):
    pos = code.index(signature)
    start = code.index('{', pos)
    depth = 1
    for end in range(start + 1, len(code)):
        depth += (code[end] == '{') - (code[end] == '}')
        if depth == 0:
            return code[pos:end+1]
    raise ValueError(signature)

def line(code, signature):
    return next(row for row in code.splitlines() if signature in row)

members = [
    block(daily, 'internal enum Act'), block(daily, 'sealed class State'),
    line(daily, 'readonly ConditionalWeakTable<Pawn,State> states'),
    line(daily, 'int StyleFor('), line(daily, 'static float Beat('),
    block(daily, 'internal static bool HeldAnchor('),
    block(daily, 'internal static bool DrawHeldItem('),
    block(daily, 'internal static bool Apply('),
]
if 'static ModelHandle ToolHandle(' in daily:
    members.append(block(daily, 'static ModelHandle ToolHandle('))
if 'static bool CurrentHold(' in daily:
    members.append(daily[daily.index('static bool CurrentHold('):daily.index(';',daily.index('static bool CurrentHold('))+1])
# Older revisions lack the two render lifecycle events. Keep their sampling behavior as shipped.
for signature in ('internal static void BeginFigure(Pawn pawn)', 'internal static void ConfirmHold(Pawn pawn,int submittedHands)'):
    members.append(block(daily, signature) if signature in daily else signature + '{}')
members.append(line(daily, 'bool OwnsItem('))
(out/'Daily.production.cs').write_text('using System.Runtime.CompilerServices;\nnamespace Fixture;\nstatic partial class DailyHands {\n' + '\n'.join(members) + '\n}\n')
(out/'HandMotion.production.cs').write_text('namespace Fixture;\nstatic partial class HandMotion {\n'+line(motion,'static float Smooth(')+'\n'+block(motion,'public static Vector3 TransitionFromSide(')+'\n'+block(motion,'public static Vector3 Transition(')+'\n}')

(out/'HandPoses.production.cs').write_text('namespace Fixture;\nstatic partial class HandPoses {\n' +
    block(poses, 'public static void Draw(FigureFrame f,') +
    ('\n' + line(poses, '[ThreadStatic] static bool drawingHands;') + '\n' +
     block(poses, 'static void DrawHands(FigureFrame f,') if 'static void DrawHands(FigureFrame f,' in poses else '') + '\n}\n')

# Preserve the real figure-entry code through its first eligibility return. The
# fixture replaces body rendering between that guard and the hand pass.
signature = 'static bool Draw' if 'static bool Draw(FigureFrame f' in playback else 'static void Draw'
start = playback.index(signature + '(FigureFrame f')
end = 'return replacedBody;' if signature == 'static bool Draw' else ''
guard = playback[start:playback.index('  try{', start)]
# Only the hand lifecycle is exercised here. Discard the equipment body output.
guard = guard.replace(',out Matrix4x4 drawnBody', '').replace('  drawnBody=default;', '')
(out/'FigureEntry.production.cs').write_text('namespace Fixture;\nstatic partial class PlaybackMod {\npublic ' +
    guard + 'HandPoses.Draw(f,Matrix4x4.identity,new MaterialPropertyBlock());\n' + end + '\n}\n}\n')
