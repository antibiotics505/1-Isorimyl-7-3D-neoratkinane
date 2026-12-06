int failures=0;
void Check(string name,bool ok){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
void Present(Pawn p,float size)=>WeaponEquipment59.Pass(p,()=>{
    WeaponEquipment59.Observe(p,size);
    WeaponEquipment59.Draw(p);
});
var pawn=WeaponEquipment59.Unseen();
var first=WeaponEquipment59.NewShot(pawn);
WeaponEquipment59.Fire(first);
Check("unseen weapon at launch leaves its native projectile visible",WeaponEquipment59.NativeDraw(first)&&WeaponEquipment59.PostDraws==0);
Check("declined release does not hide the loaded appearance",WeaponEquipment59.Loaded(pawn));
Time.frameCount++;
Present(pawn,3);
Check("a later drawn weapon does not adopt the earlier native projectile",WeaponEquipment59.NativeDraw(first)&&WeaponEquipment59.PostDraws==0);
var second=WeaponEquipment59.NewShot(pawn);
WeaponEquipment59.Fire(second);
Check("witnessed launch transfers the real loaded part",!WeaponEquipment59.Loaded(pawn));
int draws=WeaponEquipment59.PostDraws;
Check("separate witnessed launch draws at its own scale",!WeaponEquipment59.NativeDraw(second)&&
    WeaponEquipment59.PostDraws==draws+1&&WeaponEquipment59.SubmittedFlightScale==3);
Check("second valid launch cannot rebind the first projectile",WeaponEquipment59.NativeDraw(first));

var loadedPawn=WeaponEquipment59.Unseen();
var loadedShot=WeaponEquipment59.NewShot(loadedPawn);
Check("restored projectile waits for a valid weapon drawing",WeaponEquipment59.NativeDraw(loadedShot));
Present(loadedPawn,7);
draws=WeaponEquipment59.PostDraws;
Check("first visible weapon drawing still binds an unseen saved projectile",!WeaponEquipment59.NativeDraw(loadedShot)&&
    WeaponEquipment59.PostDraws==draws+1&&WeaponEquipment59.SubmittedFlightScale==7);
var flatPawn=WeaponEquipment59.Unseen();
var flatShot=WeaponEquipment59.NewShot(flatPawn);
Api.Dev.View3DActive=false;
WeaponEquipment59.Fire(flatShot);
Api.Dev.View3DActive=true;
Present(flatPawn,9);
Check("live projectile launched in the native view keeps that appearance after switching to 3D",WeaponEquipment59.NativeDraw(flatShot));
return failures==0?0:1;
