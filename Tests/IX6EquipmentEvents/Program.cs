int failures=0;
void Check(string name,bool success){Console.WriteLine((success?"PASS ":"FAIL ")+name);if(!success)++failures;}
var gun=WeaponEquipment59.Pawn();
WeaponEquipment59.Pass(gun,()=>WeaponEquipment59.Observe(gun));
Check("body approval without any submitted weapon retains native flash",WeaponEquipment59.NativeFlash(gun));
int reports=Api.Reports,cards=WeaponEquipment59.EffectCalls;
WeaponEquipment59.Pass(gun,()=>{WeaponEquipment59.Observe(gun);WeaponEquipment59.Draw(gun,main:false);});
Check("rejected main surface publishes no muzzle",Api.Reports==reports);
Check("rejected main surface emits no visible effects",WeaponEquipment59.EffectCalls==cards);
Check("rejected main surface retains native flash",WeaponEquipment59.NativeFlash(gun));
WeaponEquipment59.Pass(gun,()=>{WeaponEquipment59.Observe(gun);WeaponEquipment59.Draw(gun,muzzle:false);});
Check("rejected separate muzzle surface publishes no muzzle",Api.Reports==reports);
Check("rejected separate muzzle surface retains native flash",WeaponEquipment59.NativeFlash(gun));
Check("between draws a rejected socket cannot supply its coordinates",WeaponEquipment59.SocketDepth(gun)==null);
WeaponEquipment59.Pass(gun,()=>{WeaponEquipment59.Observe(gun);WeaponEquipment59.Draw(gun);});
Check("displayed muzzle accepts shot event after draw",!WeaponEquipment59.NativeFlash(gun));
Check("successful main and socket report once",Api.Reports==reports+1);
Check("between draws the visible socket retains its coordinates",WeaponEquipment59.SocketDepth(gun)==1);
var previousMap=gun.Map;gun.Map=new();
Check("moving maps invalidates the preceding flash",WeaponEquipment59.NativeFlash(gun));gun.Map=previousMap;
var previousItem=gun.equipment.Primary;gun.equipment.Primary=new();
Check("changing equipment does not inherit previous flash",WeaponEquipment59.NativeFlash(gun));gun.equipment.Primary=previousItem;
WeaponEquipment59.Pass(gun,()=>{
    WeaponEquipment59.Observe(gun,4);WeaponEquipment59.Draw(gun);
    try{WeaponEquipment59.Pass(gun,()=>{WeaponEquipment59.Observe(gun,11);throw new ArithmeticException();});}catch(ArithmeticException){}
    Check("unwound inner pass restores the outer shot owner",!WeaponEquipment59.NativeFlash(gun));
});
Check("completed outer pass publishes its submitted socket",WeaponEquipment59.SocketDepth(gun)==4);
Time.frameCount++;
Check("one-frame display still accepts between-draw shot",!WeaponEquipment59.NativeFlash(gun));
Time.frameCount++;
Check("old display returns flash to host",WeaponEquipment59.NativeFlash(gun));
try{WeaponEquipment59.Pass(gun,()=>{WeaponEquipment59.Observe(gun);WeaponEquipment59.Draw(gun);throw new ArithmeticException();});}catch(ArithmeticException){}
Check("faulted outer figure cannot claim the next shot",WeaponEquipment59.NativeFlash(gun));
var arrow=WeaponEquipment59.Pawn(arrow:true);
WeaponEquipment59.Pass(arrow,()=>{WeaponEquipment59.Observe(arrow,2);WeaponEquipment59.Draw(arrow,flight:false);});
Check("missing loaded mesh retains native flying appearance",WeaponEquipment59.Flight(arrow)==null);
WeaponEquipment59.Pass(arrow,()=>{WeaponEquipment59.Observe(arrow,3);WeaponEquipment59.Draw(arrow);});
Check("actual loaded mesh contributes its rendered scale",WeaponEquipment59.Flight(arrow)==3);
WeaponEquipment59.Pass(arrow,()=>{WeaponEquipment59.Observe(arrow,9);WeaponEquipment59.Draw(arrow,main:false);});
Check("subsequent failed main cannot replace native projectile scale",WeaponEquipment59.Flight(arrow)==null);
var nestedGun=WeaponEquipment59.Pawn();
WeaponEquipment59.Pass(nestedGun,()=>{
    WeaponEquipment59.Observe(nestedGun,5);
    Check("query before first submission reads the active placement",WeaponEquipment59.SocketDepth(nestedGun)==5);
    WeaponEquipment59.Draw(nestedGun);
    Check("query after accepted socket reads the submitted placement",WeaponEquipment59.SocketDepth(nestedGun)==5);
    WeaponEquipment59.Pass(nestedGun,()=>{
        WeaponEquipment59.Observe(nestedGun,17);
        WeaponEquipment59.Draw(nestedGun,muzzle:false);
        Check("inner rejected socket does not publish an outer or sampled socket",WeaponEquipment59.SocketDepth(nestedGun)==null);
    });
    Check("outer accepted socket resumes after inner rejection",WeaponEquipment59.SocketDepth(nestedGun)==5);
    WeaponEquipment59.Draw(nestedGun,main:false);
    Check("later failed attempt retires the earlier socket of this pass",WeaponEquipment59.SocketDepth(nestedGun)==null);
    Check("later failed attempt returns its flash to the host",WeaponEquipment59.NativeFlash(nestedGun));
    WeaponEquipment59.Draw(nestedGun);
    try{WeaponEquipment59.Draw(nestedGun,fault:true);}catch(ArithmeticException){}
    Check("caught surface exception retires the earlier socket of this pass",WeaponEquipment59.SocketDepth(nestedGun)==null);
});
Check("completed pass cannot publish an earlier superseded attempt",WeaponEquipment59.NativeFlash(nestedGun));
return failures==0?0:1;
