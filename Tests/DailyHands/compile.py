"""Build the checkout's managed action and handoff methods against a small host fixture."""
import pathlib
import sys

source = pathlib.Path(sys.argv[1]) / 'Source'
out = pathlib.Path(sys.argv[2])
out.mkdir(exist_ok=True, parents=True)
daily = (source/'DailyHands.cs').read_text()
motion = (source/'HandMotion.cs').read_text()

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
if 'static bool CurrentHold(' in daily:
    members.append(daily[daily.index('static bool CurrentHold('):daily.index(';',daily.index('static bool CurrentHold('))+1])
(out/'Daily.production.cs').write_text('using System.Runtime.CompilerServices;\nnamespace Fixture;\nstatic partial class DailyHands {\n' + '\n'.join(members) + '\n}\n')
(out/'HandMotion.production.cs').write_text('namespace Fixture;\nstatic class HandMotion {\n'+line(motion,'static float Smooth(')+'\n'+block(motion,'public static Vector3 TransitionFromSide(')+'\n'+block(motion,'public static Vector3 Transition(')+'\n}')
