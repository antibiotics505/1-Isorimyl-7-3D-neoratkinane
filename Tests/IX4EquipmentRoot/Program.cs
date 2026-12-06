int failures=0;
void Check(string name,bool ok){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
bool Near(Vector3 a,Vector3 b)=>System.Numerics.Vector3.Distance(a.V,b.V)<.0002f;
var pawn=new Pawn();
var f=new FigureFrame {Pawn=pawn,Body=Matrix4x4.Translate(new(3,0,7))};
var localPalm=new Vector3(1,1,-.125f);
var localMuzzle=new Vector3(1,1,2);
var localMesh=new Vector3(1,0,0);
EquipmentHands.Resolve=WeaponEquipment59.Resolve;

void Render(string pass)=>WeaponEquipment59.InPass(pawn,()=>{
    var body=BodyProfile53.Root(f);
    Vector3 left=default,right=default;
    EquipmentHands.Apply(f,body,ref left,ref right,out var leftHeld,out var rightHeld);
    Check(pass+" hand keeps the sampled local grip",rightHeld&&!leftHeld&&Near(right,localPalm));
    Check(pass+" queried socket uses this figure root",WeaponEquipment59.TrySocketDrawingWorld(pawn,pawn.equipment.Primary,"muzzle",out var point,out var axis)
        &&Near(point,body.MultiplyPoint3x4(localMuzzle))&&Near(axis,body.MultiplyVector(new(0,0,1)).normalized));
    var physical=Matrix4x4.Scale(new(1,Api.HeightSquash,1))*body;
    Check(pass+" submitted mesh uses this figure root",WeaponEquipment59.Submit(pawn)
        &&Near(WeaponEquipment59.Mesh.MultiplyPoint3x4(default),physical.MultiplyPoint3x4(localMesh)));
    Check(pass+" reported muzzle matches this placed mesh",Near(Api.ReportedMuzzle,physical.MultiplyPoint3x4(localMuzzle)));
});
Render("first");
f.Body=Matrix4x4.Translate(new(23,6,-4));
Render("translated");
f.Body*=Matrix4x4.RotateY(MathF.PI/2);
pawn.Relative=.75f;
Render("turned and resized");
Check("a paused render rebind preserves the one local animation sample",WeaponEquipment59.Samples==1&&Time.frameCount==72);
pawn=new Pawn();
f=new FigureFrame{Pawn=pawn,Body=Matrix4x4.Translate(new(8,3,-2))};
Render("fixed matrix control");
pawn.Relative=1.25f;
Render("profile scale alone");
var aimed=new Pawn{Aiming=true};
var aiming=new FigureFrame{Pawn=aimed,Body=Matrix4x4.Translate(new(2,1,3))};
void AimPass()=>WeaponEquipment59.InPass(aimed,()=>{
    Vector3 l=default,r=default;
    EquipmentHands.Apply(aiming,BodyProfile53.Root(aiming),ref l,ref r,out _,out _);
    WeaponEquipment59.Submit(aimed);
});
AimPass();
int aimSamples=WeaponEquipment59.Samples;
var physicalScale=Matrix4x4.Scale(new(1,Api.HeightSquash,1));
aiming.Body=Matrix4x4.Translate(new(15,2,-4));
AimPass();
var placed=(physicalScale*BodyProfile53.Root(aiming)).MultiplyPoint3x4(localMuzzle);
Check("aim translates to the current origin with its sampled direction",Near(Api.ReportedMuzzle,placed)
    &&WeaponEquipment59.TrySocketDrawingWorld(aimed,aimed.equipment.Primary,"muzzle",out _,out var axis)&&Near(axis,new(0,0,1)));
aiming.Body*=Matrix4x4.RotateY(MathF.PI*.5f);
AimPass();
Check("rotating an aiming figure preserves world direction until its next solve",
    WeaponEquipment59.TrySocketDrawingWorld(aimed,aimed.equipment.Primary,"muzzle",out _,out var axisAfterTurn)&&Near(axisAfterTurn,new(0,0,1))
    &&WeaponEquipment59.Samples==aimSamples);
Time.frameCount++;
AimPass();
Check("next frame solves the world direction in the new basis",
    WeaponEquipment59.TrySocketDrawingWorld(aimed,aimed.equipment.Primary,"muzzle",out _,out var refreshed)&&Near(refreshed,new(0,0,1))&&WeaponEquipment59.Samples==aimSamples+1);
return failures==0?0:1;
