// Compare two consumer contracts with the same production ribbon and clock.
// Neither policy supplies evidence about which one the shipped renderer uses.
var pawn = new Pawn();
Find.TickManager = new() { TicksGame = 600 };
WeaponEquipment59.Swinging = true;
var start = Matrix4x4.Translate(new(1, 0, 0));
var attack = Matrix4x4.Translate(new(2, 0, 0));
void Draw(Matrix4x4 root, bool sampling) {
    WeaponEquipment59.InPass(pawn, () => WeaponEquipment59.SetDraw(pawn, root, swinging: sampling));
}
void ClearHostRecords() {
    LayerSink.Commands.Clear();
    Api.QueuedRibbons.Clear();
    Api.Ribbons.Clear();
}
LayerSink.Layer HeatDraw() {
    if (LayerSink.Commands.Count != 2 || !WeaponEquipment59.Heat(LayerSink.Commands[0].Material) ||
        !WeaponEquipment59.Glow(LayerSink.Commands[1].Material))
        throw new Exception("Expected exactly one two-layer ribbon");
    return LayerSink.Commands[0];
}
static Func<(Color[] Vertices, LayerSink.Parameters Shader)> Queue(LayerSink.Layer cmd) {
#if RETAIN_FRAME
    Mesh mesh = cmd.Mesh;
    MaterialPropertyBlock block = cmd.Block;
    return () => (mesh.colors, WeaponEquipment59.ReadParameters(block));
#else
    var copy = (cmd.Mesh.colors, WeaponEquipment59.ReadParameters(cmd.Block));
    return () => copy;
#endif
}
Draw(start, true);
Time.frameCount++;
Find.TickManager.TicksGame++;
Draw(attack, true);
var first = HeatDraw();
var expectedColours = first.Mesh.colors;
var expectedHeat = first.Entry;
var slot = new WeakReference<Mesh>(first.Mesh);
var shaderSlot = new WeakReference<MaterialPropertyBlock>(first.Block);
var consumeFirst = Queue(first);
first = null;
ClearHostRecords();

// Observe another ordinary draw, with the same swing fading and no nested hook.
Time.frameCount++;
Find.TickManager.TicksGame++;
Draw(attack, false);
var next = HeatDraw();
if (!(slot.TryGetTarget(out var previousMesh) && ReferenceEquals(previousMesh, next.Mesh) &&
      shaderSlot.TryGetTarget(out var previousBlock) && ReferenceEquals(previousBlock, next.Block) &&
      !expectedColours.SequenceEqual(next.Mesh.colors) && next.Entry.Colour.a < expectedHeat.Colour.a))
    throw new Exception("Inconclusive: expected a later draw to rewrite the same mesh and heat block");
Console.WriteLine($"PASS consecutive frames reuse slots with different payloads; heat alpha {expectedHeat.Colour.a:F3} -> {next.Entry.Colour.a:F3}");

var read = consumeFirst();
bool sameVertices = read.Vertices.SequenceEqual(expectedColours);
bool sameShader = read.Shader == expectedHeat;
Console.WriteLine($"{(sameVertices && sameShader ? "PASS" : "FAIL")} frame N consumed after N+1 retains its submitted data (vertex colours={sameVertices}, heat parameters={sameShader})");
return sameVertices && sameShader ? 0 : 1;
