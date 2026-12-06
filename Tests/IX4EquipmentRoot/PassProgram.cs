int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
bool Near(Vector3 a,Vector3 b)=>System.Numerics.Vector3.Distance(a.V,b.V)<.0003f;
EquipmentHands.Resolve=WeaponEquipment59.Resolve;
foreach(bool aim in new[]{false,true}){
    var pawn=new Pawn{Aiming=aim};
    var outer=new FigureFrame{Pawn=pawn,Body=Matrix4x4.Translate(new(3,2,7))};
    var inner=new FigureFrame{Pawn=pawn,Body=Matrix4x4.Translate(new(23,6,-4))*Matrix4x4.RotateY(MathF.PI/2)};
    string mode=aim?"world aim":"local pose";
    int before=WeaponEquipment59.Samples;
    var squash=Matrix4x4.Scale(new(1,Api.HeightSquash,1));
    void Inspect(FigureFrame frame,string tag,bool resolve){
        var root=BodyProfile53.Root(frame);
        // Held contact is in the actor's basis, aim is in world space.
        var pivot=root.MultiplyPoint3x4(new(1,1,0));
        var forward=root.MultiplyVector(new(0,0,1)).normalized;
        var direction=aim?new Vector3(0,0,1):forward;
        var reach=root.MultiplyVector(new(0,0,2)).V.Length();
        var expectedTip=pivot+direction*reach;
        var expectedHand=pivot-direction*(reach*.125f/2);
        if(resolve){
            Vector3 left=default,right=default;
            EquipmentHands.Apply(frame,root,ref left,ref right,out _,out var held);
            Check(mode+" "+tag+" hand follows this pass contact",held&&Near(root.MultiplyPoint3x4(right),expectedHand));
        }
        Check(mode+" "+tag+" socket uses this pass point and axis",
            WeaponEquipment59.TrySocketDrawingWorld(pawn,pawn.equipment.Primary,"muzzle",out var tip,out var axis)&&Near(tip,expectedTip)&&Near(axis,direction));
        Check(mode+" "+tag+" stowed attachment keeps the native body basis",
            WeaponEquipment59.TrySocketDrawingWorld(pawn,pawn.equipment.Primary,"stowed",out var stowed,out var side)&&
            Near(stowed,root.MultiplyPoint3x4(new(-2,.5f,0)))&&Near(side,root.MultiplyVector(new(1,0,0)).normalized));
        Api.Cards.Clear();
        Check(mode+" "+tag+" submits the mesh at this pass contact",WeaponEquipment59.Submit(pawn)&&
            Near(WeaponEquipment59.Mesh.MultiplyPoint3x4(new(0,1,0)),squash.MultiplyPoint3x4(pivot)));
        Check(mode+" "+tag+" reported muzzle uses this pass tip",Near(Api.ReportedMuzzle,squash.MultiplyPoint3x4(expectedTip)));
        Check(mode+" "+tag+" visible flash cards use this pass tip and axis",Api.Cards.Count==2&&
            Near(Api.Cards[0],squash.MultiplyPoint3x4(expectedTip)+direction*.07f)&&
            Near(Api.Cards[1],squash.MultiplyPoint3x4(expectedTip)+direction*.10f));
    }
    WeaponEquipment59.InPass(pawn,()=>{
        Inspect(outer,"outer",true);
        WeaponEquipment59.InPass(pawn,()=>{
            var declined=new FigureFrame{Pawn=pawn,Body=inner.Body,Hidden=0};
            WeaponEquipment59.Resolve(declined,declined.Body);
            Check(mode+" rejected inner cannot read an outer socket",
                !WeaponEquipment59.TrySocketDrawingWorld(pawn,pawn.equipment.Primary,"muzzle",out _,out _));
        });
        try{
            WeaponEquipment59.InPass(pawn,()=>{
                Inspect(inner,"translated and turned inner",true);
                throw new ArithmeticException("interrupted draw");
            });
        }catch(ArithmeticException){}
        Inspect(outer,"resumed outer",false);
    });
    Check(mode+" nested placements share one animation sample",WeaponEquipment59.Samples==before+1&&Time.frameCount==72);
}
var swapPawn=new Pawn();
var first=swapPawn.equipment.Primary;
var changed=new Thing();
var frame=new FigureFrame{Pawn=swapPawn,Body=Matrix4x4.identity};
int swapSamples=WeaponEquipment59.Samples;
WeaponEquipment59.InPass(swapPawn,()=>{
    WeaponEquipment59.Resolve(frame,frame.Body);
    WeaponEquipment59.InPass(swapPawn,()=>{
        swapPawn.equipment.Primary=changed;
        var inner=Matrix4x4.Translate(new(5,4,-2));
        Check("changed inner item earns its own sample",
            WeaponEquipment59.Resolve(frame,inner).Item==changed&&
            WeaponEquipment59.TrySocketDrawingWorld(swapPawn,changed,"muzzle",out var tip,out _)&&Near(tip,inner.MultiplyPoint3x4(new(1,1,2))));
    });
    swapPawn.equipment.Primary=first;
    Check("return restores the original item and its sampled coordinates without another solve",
        WeaponEquipment59.TrySocketDrawingWorld(swapPawn,first,"muzzle",out var tip,out _)&&Near(tip,new(1,1,2))&&
        WeaponEquipment59.Samples==swapSamples+2);
});
var bladePawn=new Pawn();var swing=new FigureFrame{Pawn=bladePawn};
WeaponEquipment59.Swinging=true;
var firstSwing=Matrix4x4.Translate(new(10,2,-3));var nextSwing=Matrix4x4.Translate(new(11,2,-3));
var innerSwing=Matrix4x4.Translate(new(17,6,8))*Matrix4x4.RotateY(MathF.PI/2);
var physical=Matrix4x4.Scale(new(1,Api.HeightSquash,1));
void SwingAt(Matrix4x4 root){
    WeaponEquipment59.Resolve(swing,root);
    Api.Ribbons.Clear();WeaponEquipment59.Submit(bladePawn);
}
void VerifyRibbon(string where,Matrix4x4 root){
    var delta=physical*root*(physical*nextSwing).inverse;
    var firstPoint=(physical*firstSwing).MultiplyPoint3x4(new(1,1,0));
    var nowPoint=(physical*nextSwing).MultiplyPoint3x4(new(1,1,0));
    var oldTip=(physical*firstSwing).MultiplyPoint3x4(new(1,1,2.28f));
    var normal=Api.Ribbons.Count==2?Api.Ribbons[1]:Array.Empty<Vector3>();
    var heat=Api.Ribbons.Count==2?Api.Ribbons[0]:Array.Empty<Vector3>();
    Check(where+" slash renders both historical blade contacts in this pass",
        normal.Length==24&&Near(normal[0],delta.MultiplyPoint3x4(firstPoint))&&Near(normal[1],delta.MultiplyPoint3x4(oldTip))&&Near(normal[2],delta.MultiplyPoint3x4(nowPoint)));
    Check(where+" distortion pivots its enlarged arc at this pass blade",
        heat.Length==24&&Near(heat[0],delta.MultiplyPoint3x4(nowPoint+(firstPoint-nowPoint)*1.22f))&&Near(heat[2],delta.MultiplyPoint3x4(nowPoint)));
}
WeaponEquipment59.InPass(bladePawn,()=>SwingAt(firstSwing));
WeaponEquipment59.CombatClock+=1;Time.frameCount++;
WeaponEquipment59.InPass(bladePawn,()=>{
    SwingAt(nextSwing);VerifyRibbon("moving outer",nextSwing);
    WeaponEquipment59.InPass(bladePawn,()=>{SwingAt(innerSwing);VerifyRibbon("paused translated and turned inner",innerSwing);});
    Api.Ribbons.Clear();WeaponEquipment59.Submit(bladePawn);VerifyRibbon("restored outer",nextSwing);
});
return failures==0?0:1;
