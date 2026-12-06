using System.Reflection;
using System.Reflection.Emit;

class Pawn {}
record struct Rect(float X, float Y, float W, float H);
struct Vector2 {}
static class Rects {
    public static Rect RoundedCeil(Rect value) => value;
    public static void Touch(ref Rect value) => value.X++;
}
class SpeakerBubble {
    public Pawn Speaker;
    public bool Draw(Vector2 pos, bool show, float scale) {
        Rect one = default;
        Rects.Touch(ref one);
        return true;
    }
}
class PairBubble : SpeakerBubble { public Pawn Recipient; }
class ComplexBubble {
    public bool Draw(Vector2 pos, bool show, float scale) {
        Rect one = default, two = default;
        Rects.Touch(ref one);
        Rects.Touch(ref two);
        return true;
    }
}
class NoRectBubble { public bool Draw(Vector2 pos, bool show, float scale) => true; }
namespace Bubbles { public static class Settings { public static bool Activated; } }

// Harmony is represented by an instruction list and registration counter. The CLR
// type, field, LocalVariableInfo and MethodInfo objects come from the compiled fixtures.
record HarmonyMethod(Type Owner, string Name);
record CodeInstruction(OpCode opcode, object operand = null);
class Harmony {
    public int Patches;
    public void Patch(MethodInfo draw, HarmonyMethod postfix, HarmonyMethod transpiler) => Patches++;
}
static class AccessTools {
    internal static Type Bubble;
    public static Type TypeByName(string name) => name == "Bubbles.Core.Bubble" ? Bubble : null;
    public static MethodInfo Method(Type t, string name, Type[] args = null) =>
        args == null ? t.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                     : t.GetMethod(name, args);
    public static ConstructorInfo Constructor(Type t, Type[] args) => t.GetConstructor(args);
}
static partial class EmoteComposite {
    static FieldInfo externalBubbleEnabled, externalBubblePawn;
    static void RecordExternalBubble() {}
    static void ShiftExternalBubble() {}
    static void ShiftIsoNameplate() {}
    static bool Registers(Type type, int patches, string speaker) {
        AccessTools.Bubble = type;
        externalBubbleEnabled = externalBubblePawn = null;
        var harmony = new Harmony();
        InstallExternalBubbleLayout(harmony);
        return harmony.Patches == patches && externalBubblePawn?.Name == speaker;
    }
    static bool Adjusts(Type type, bool expectShift, bool iso) {
        var draw = type.GetMethod("Draw");
        var code = iso
            ? new[] { new CodeInstruction(OpCodes.Call, typeof(Rect).GetConstructors().Single()) }
            : new[] { new CodeInstruction(OpCodes.Call, typeof(Rects).GetMethod("RoundedCeil")), new CodeInstruction(OpCodes.Stloc_0) };
        var result = (iso ? AdjustIsoNameplateRect(code, draw) : AdjustExternalBubbleRect(code, draw)).ToArray();
        return expectShift ? result.Length == code.Length + 3 && result[^1].opcode == OpCodes.Call
                           : result.SequenceEqual(code);
    }
    public static int Main() {
        int fail = 0;
        void Check(string name, Func<bool> test) {
            try {
                if (!test()) throw new Exception("unexpected hook or field");
                Console.WriteLine("PASS " + name);
            } catch (Exception e) {
                fail++;
                Console.WriteLine("FAIL " + name + ": " + e.GetType().Name + " " + e.Message);
            }
        }
        Check("absent optional mod leaves hooks alone", () => Registers(null, 0, null));
        Check("unique speaker keeps its binding", () => Registers(typeof(SpeakerBubble), 1, "Speaker"));
        Check("two pawn fields permit generic placement without guessing the speaker", () => Registers(typeof(PairBubble), 1, null));
        foreach (bool iso in new[] { false, true }) {
            string label = iso ? "nameplate" : "bubble";
            Check(label + " unique rectangle keeps the layout hook", () => Adjusts(typeof(SpeakerBubble), true, iso));
            Check(label + " missing rectangle preserves native instructions", () => Adjusts(typeof(NoRectBubble), false, iso));
            Check(label + " ambiguous rectangles preserve native instructions", () => Adjusts(typeof(ComplexBubble), false, iso));
        }
        Check("unsupported bubble layout registers no partial hook", () => Registers(typeof(ComplexBubble), 0, null));
        return fail == 0 ? 0 : 1;
    }
}
