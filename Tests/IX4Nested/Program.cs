int failed=0;
void Check(string name,bool ok){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
var pawn=new Pawn();
var neighbour=new Pawn();
WeaponEquipment59.Pass(neighbour,()=>{
PlaybackMod.Figure(neighbour);
WeaponEquipment59.Pass(pawn,()=>{
PlaybackMod.Figure(pawn);
Check("owned figure supplies the active native equipment capture",!WeaponEquipment59.UseNative(pawn));
Check("owned sheath has its own submitted surface",!WeaponEquipment59.NativeSheath(pawn));
Check("measurement capture keeps native geometry",WeaponEquipment59.UseNative(pawn,true));

pawn.FigureAvailable=false;
PlaybackMod.Figure(pawn);
int before=WeaponEquipment59.Submits;
Check("declined figure releases the next modern equipment capture",WeaponEquipment59.UseNative(pawn));
Check("declined figure releases the native sheath",WeaponEquipment59.NativeSheath(pawn));
Check("declined figure releases the legacy equipment draw",WeaponEquipment59.Legacy(pawn));
Check("declined figure submits no prior primary",WeaponEquipment59.Submits==before);
});
Check("another pawn keeps its valid equipment capture",!WeaponEquipment59.UseNative(neighbour));
});
WeaponEquipment59.Pass(pawn,()=>{

int before;
int mounts=SharedInventoryMount.Draws;
PlaybackMod.Figure(pawn,FigureParts.Body|FigureParts.Head);
Check("foreign body hide cannot authorize primary takeover",WeaponEquipment59.UseNative(pawn));
Check("foreign body hide cannot publish inventory mounts",SharedInventoryMount.Draws==mounts);

pawn.FigureAvailable=true;
PlaybackMod.Figure(pawn);
before=WeaponEquipment59.Submits;
Check("eligible return reacquires the legacy primary once",!WeaponEquipment59.Legacy(pawn)&&!WeaponEquipment59.Legacy(pawn)&&WeaponEquipment59.Submits==before+1);
PlaybackMod.Figure(pawn);
before=WeaponEquipment59.Submits;
Check("next owned figure draws its own legacy primary once",!WeaponEquipment59.Legacy(pawn)&&!WeaponEquipment59.Legacy(pawn)&&WeaponEquipment59.Submits==before+1);
PlaybackMod.FailAfterBody=true;
PlaybackMod.Figure(pawn);
Check("body already hidden by this provider retains the equipment handoff on a later surface fault",!WeaponEquipment59.UseNative(pawn));
Check("handoffs use a single render frame",Time.frameCount==12);
});
return failed==0?0:1;
