using SettingsPresentation;
using Verse;
using Waylith.Rendering;

var actor = new Pawn();
var portrait = new PawnCommandCapture();
var visitor = new PawnCommandCapture();
int failures = 0;
void Check(string name, bool pass) {
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
    if (!pass) failures++;
}
bool Unexpected(Pawn _) => throw new InvalidOperationException("entered a declined capture");
bool UnexpectedSubmit(IReadOnlyList<MeshDrawCommand> _, DrawPropertyArena __) =>
    throw new InvalidOperationException("submitted a declined capture");

actor.Spawned = true;
Check("map pawn cannot enter the portrait draw callback", !portrait.TryDraw(actor, Unexpected, UnexpectedSubmit));
actor.Spawned = false;
bool innerSame = true, innerOther = true, innerSubmit = true;
bool outer = portrait.TryDraw(actor, pawn => {
    MeshDrawSubmission.Add(10);
    innerSame = portrait.TryDraw(pawn, Unexpected, UnexpectedSubmit);
    innerOther = visitor.TryDraw(pawn, Unexpected, UnexpectedSubmit);
    MeshDrawSubmission.Add(11);
    return true;
}, (commands, props) => {
    innerSubmit = portrait.TryDraw(actor, Unexpected, UnexpectedSubmit);
    return commands.Select(c => c.Id).SequenceEqual(new[]{10, 11});
});
Check("active portrait rejects a second draw from its own session", !innerSame);
Check("separate portrait session respects host capture of the same pawn", !innerOther);
Check("outer submission owns its commands through both rejected attempts", outer && !innerSubmit);
bool faultSeen = false;
try {
    portrait.TryDraw(actor, _ => {
        MeshDrawSubmission.Add(20);
        throw new ApplicationException("interrupted draw");
    }, UnexpectedSubmit);
} catch (ApplicationException) { faultSeen = true; }
bool retry = portrait.TryDraw(actor, _ => {
    MeshDrawSubmission.Add(30);
    return true;
}, (commands, props) => commands.Count == 1 && commands[0].Id == 30 && !MeshDrawSubmission.IsCapturing);
Check("interrupted capture releases the host and the next portrait starts empty", faultSeen && retry);
return failures == 0 ? 0 : 1;

namespace Verse { public class Pawn { public bool Spawned; } }
namespace Waylith.Rendering {
    public readonly record struct MeshDrawCommand(int Id);
    public class DrawPropertyArena(int capacity) { public void Clear() {} }
    static class MeshDrawSubmission {
        static List<MeshDrawCommand> active;
        public static bool IsCapturing => active != null;
        public static void Add(int id) => active.Add(new(id));
        public static IDisposable BeginCapture(List<MeshDrawCommand> commands) {
            if (IsCapturing) throw new InvalidOperationException("overlapping host captures");
            active = commands;
            return new End(() => active = null);
        }
        public static IDisposable UsePropertyArena(DrawPropertyArena props) => new End(() => {});
        sealed class End(Action close) : IDisposable { public void Dispose() => close(); }
    }
}
