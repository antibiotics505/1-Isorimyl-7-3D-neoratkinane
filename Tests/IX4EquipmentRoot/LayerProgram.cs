int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
bool Near(float a,float b)=>MathF.Abs(a-b)<1e-4f;
bool SameMatrix(Matrix4x4 a,Matrix4x4 b)=>new[]{default(Vector3),Vector3.right,Vector3.up,Vector3.forward}.All(
    p=>(a.MultiplyPoint3x4(p)-b.MultiplyPoint3x4(p)).magnitude<1e-4f);
bool SameParams(LayerSink.Parameters p,LayerSink.Parameters q)=>p.Colour==q.Colour&&p.Second==q.Second&&p.Distortion==q.Distortion;
bool Heat(LayerSink.Layer layer)=>WeaponEquipment59.Heat(layer.Material)&&layer.Entry.Second==Color.white&&
    layer.Entry.Colour.r==1&&layer.Entry.Colour.g==1&&layer.Entry.Colour.b==1&&Near(layer.Entry.Distortion,.022f);
bool Glow(LayerSink.Layer layer)=>WeaponEquipment59.Glow(layer.Material)&&layer.Entry.Second==Color.white&&
    layer.Entry.Colour==new Color(.95f,.95f,.95f,1)&&Near(layer.Entry.Distortion,.022f);
var start=Matrix4x4.Translate(new(1,0,0));
var outer=Matrix4x4.Translate(new(2,0,0));
var inner=Matrix4x4.Translate(new(9,3,-4))*Matrix4x4.RotateY(.7f);
var wider=Matrix4x4.Scale(Vector3.one*1.22f);
WeaponEquipment59.Swinging=true;
Pawn Seed(){
    LayerSink.Commands.Clear();
    var p=new Pawn();
    Find.TickManager=new(){TicksGame=600};
    Time.frameCount++;
    WeaponEquipment59.InPass(p,()=>WeaponEquipment59.SetDraw(p,start));
    Time.frameCount++;
    Find.TickManager.TicksGame++;
    return p;
}
// Complete both layers before opening the second view to obtain the uninterrupted
// transforms for the same pawn animation, camera transforms and two clock samples.
var pawn=Seed();
WeaponEquipment59.InPass(pawn,()=>{
    WeaponEquipment59.SetDraw(pawn,outer);
    Time.realtimeSinceStartupAsDouble+=.012;
    WeaponEquipment59.InPass(pawn,()=>WeaponEquipment59.SetDraw(pawn,inner));
});
var reference=LayerSink.Commands.ToArray();
pawn=Seed();
LayerSink.Reenter=()=>{
    Time.realtimeSinceStartupAsDouble+=.012;
    WeaponEquipment59.InPass(pawn,()=>WeaponEquipment59.SetDraw(pawn,inner));
};
WeaponEquipment59.InPass(pawn,()=>WeaponEquipment59.SetDraw(pawn,outer));
if(LayerSink.Commands.Count!=4)throw new Exception("Expected two real two-layer submissions");
var outerHeat=LayerSink.Commands[0];
var innerHeat=LayerSink.Commands[1];
var innerGlow=LayerSink.Commands[2];
var outerGlow=LayerSink.Commands[3];
Check("the reentrant sink receives heat heat glow glow with their authored colours",
    Heat(outerHeat)&&Heat(innerHeat)&&Glow(innerGlow)&&Glow(outerGlow));
Check("the later nested time has a distinct upload and fade",
    !ReferenceEquals(outerHeat.Mesh,innerHeat.Mesh)&&!outerHeat.VertexColours.SequenceEqual(innerHeat.VertexColours)
    &&Near(outerHeat.Entry.Colour.a,.9f)&&Near(innerHeat.Entry.Colour.a,.9f*(1-.012f/.09f)));
Check("both nested layers use their own mesh",ReferenceEquals(innerHeat.Mesh,innerGlow.Mesh));
Check("both outer layers use the outer submission mesh after reentry",ReferenceEquals(outerHeat.Mesh,outerGlow.Mesh));
Check("outer glow carries the outer vertex fade after reentry",outerHeat.VertexColours.SequenceEqual(outerGlow.VertexColours));
Check("both outer layer matrices use the outer pivot and scale",SameMatrix(outerHeat.Matrix,outerGlow.Matrix*wider)&&SameMatrix(outerHeat.Matrix,reference[0].Matrix)
    &&SameMatrix(outerGlow.Matrix,reference[1].Matrix));
Check("both nested layer matrices use the translated and rotated inner view",
    SameMatrix(innerHeat.Matrix,innerGlow.Matrix*wider)&&SameMatrix(innerHeat.Matrix,reference[2].Matrix)
    &&SameMatrix(innerGlow.Matrix,reference[3].Matrix)&&!SameMatrix(outerGlow.Matrix,innerGlow.Matrix));
Check("a returning synchronous heat sink reads its original shader parameters",SameParams(outerHeat.Consumed,outerHeat.Entry));
Check("the nested sink reads both authored layer colours immediately",
    SameParams(innerHeat.Consumed,innerHeat.Entry)&&SameParams(innerGlow.Consumed,innerGlow.Entry));

pawn=Seed();
WeaponEquipment59.InPass(pawn,()=>WeaponEquipment59.SetDraw(pawn,outer));
Time.realtimeSinceStartupAsDouble+=.012;
WeaponEquipment59.InPass(pawn,()=>WeaponEquipment59.SetDraw(pawn,inner,swinging:false));
if(LayerSink.Commands.Count!=4)throw new Exception("Expected two sequential heat and glow submissions");
var first=LayerSink.Commands[0];var firstGlow=LayerSink.Commands[1];
var second=LayerSink.Commands[2];var secondGlow=LayerSink.Commands[3];
Check("ordinary snapshot-on-submit keeps both material colours and later fade",
    Heat(first)&&Glow(firstGlow)&&Heat(second)&&Glow(secondGlow)&&Near(first.Entry.Colour.a,.9f)&&Near(second.Entry.Colour.a,.9f*(1-.012f/.09f))
    &&LayerSink.Commands.All(c=>SameParams(c.Consumed,c.Entry)));
Check("late mesh consumption uses each submitted version for its two layers",
    ReferenceEquals(first.Mesh,firstGlow.Mesh)&&ReferenceEquals(second.Mesh,secondGlow.Mesh)
    &&!ReferenceEquals(first.Mesh,second.Mesh)&&LayerSink.Commands.All(c=>c.Mesh.colors.SequenceEqual(c.VertexColours)));
Check("late layer matrices retain both passes' pivots and authored scale",
    SameMatrix(first.Matrix,firstGlow.Matrix*wider)&&SameMatrix(second.Matrix,secondGlow.Matrix*wider));
Check("late first heat retains its colour and distortion after the next call",SameParams(first.Late,first.Entry));
Check("late second heat retains its separate fade after its glow",SameParams(second.Late,second.Entry));
Check("late glow submissions retain their authored shader parameters",
    SameParams(firstGlow.Late,firstGlow.Entry)&&SameParams(secondGlow.Late,secondGlow.Entry));
// Also expose the frame boundary. The public checkouts do not supply a GPU
// completion receipt, so a host retaining references even longer needs Windows evidence.
Time.frameCount++;
Find.TickManager.TicksGame++;
WeaponEquipment59.InPass(pawn,()=>WeaponEquipment59.SetDraw(pawn,outer,swinging:false));
Console.WriteLine($"Next frame reused slot: {ReferenceEquals(first.Mesh,LayerSink.Commands[^2].Mesh)}; "+
    $"the first frame's vertices still have their original colours: {first.Mesh.colors.SequenceEqual(first.VertexColours)}");
return failures==0?0:1;
