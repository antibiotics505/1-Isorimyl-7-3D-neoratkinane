// Observe the actual arguments at the missing IsoRim submission boundary.
// Snapshot-on-entry and retaining references until later are independent consumers.
static class LayerSink {
    internal readonly record struct Parameters(Color Colour,Color Second,float Distortion);
    internal sealed record Layer(Mesh Mesh, Material Material, Matrix4x4 Matrix, MaterialPropertyBlock Block) {
        public Parameters Entry {get;}=WeaponEquipment59.ReadParameters(Block);
        public Color[] VertexColours {get;}=Mesh.colors;
        public Parameters Consumed {get;set;}
        public Parameters Late=>WeaponEquipment59.ReadParameters(Block);
    }
    internal static List<Layer> Commands=new();
    internal static Action Reenter;
    internal static void Submit(Mesh mesh, Material material, Matrix4x4 matrix, MaterialPropertyBlock block) {
        var cmd=new Layer(mesh,material,matrix,block);
        Commands.Add(cmd);
        var nested=Reenter;
        Reenter=null;
        nested?.Invoke();
        cmd.Consumed=cmd.Late;
    }
}
static partial class WeaponEquipment59 {
    internal static LayerSink.Parameters ReadParameters(MaterialPropertyBlock block)=>
        new(block.GetColor(fxColour),block.GetColor(fxSecond),block.GetFloat(fxDistortion));
    internal static bool Heat(Material m)=>ReferenceEquals(m,heatMaterial);
    internal static bool Glow(Material m)=>ReferenceEquals(m,slashMaterial);
}
