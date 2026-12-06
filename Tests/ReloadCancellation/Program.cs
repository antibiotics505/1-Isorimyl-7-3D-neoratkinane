using Fixture;
using static Fixture.ReloadTypes;
int failures=0;
void Check(string name,bool passes){
    Console.WriteLine($"{(passes?"PASS":"FAIL")} {name}");
    if(!passes)failures++;
}
var ammoDef=new Def{defName="ammo"};
var ammo=new ComparableAmmo{def=ammoDef};
var weapon=new Thing{def=new(){defName="launcher"},Reloadable=new(){AmmoDef=ammoDef,BaseReloadTicks=40}};
var pawn=new Pawn{Spawned=true};pawn.equipment.Primary=weapon;pawn.carryTracker.CarriedThing=ammo;
pawn.CurJob=new(){def=new(){defName="Reload"}};pawn.CurJob.targetA.Thing=weapon;
var driver=new JobDriver_Reload{ticksLeftThisToil=20,toil=new(){defaultCompleteMode=ToilCompleteMode.Delay,defaultDuration=40}};
pawn.jobs.curDriver=driver;
var frame=new FigureFrame{Pawn=pawn};
Time.frameCount=23;Find.TickManager.Paused=true;Find.TickManager.TicksGame=750;BodyPartMotion.Clock=750;
Check("native fixture begins with a visible load",WeaponEquipment59.Resample(frame)&&WeaponEquipment59.OwnsCarried(frame,default));
int captures=WeaponEquipment59.Builds;
Check("equal sample reuses the cached pose",WeaponEquipment59.Resample(frame)&&WeaponEquipment59.Builds==captures);
WeaponEquipment59.ClaimHands(pawn);
Check("valid hand claim preserves authored partial weights",WeaponEquipment59.GripWeights(pawn)==(.4f,.6f));
driver.ended=true;
Check("cancelled claim drops obsolete hand weights",WeaponEquipment59.GripWeights(pawn)==(1f,1f));
Check("same-frame native carried path releases cancelled load",WeaponEquipment59.CarrierUsesNative(pawn));
Check("stale legacy pass relinquishes weapon suppression",WeaponEquipment59.LegacyUsesNative(pawn));
Check("fresh modern submission rejects stale pose",!WeaponEquipment59.ModernSubmits(pawn));
Check("no stale geometry was submitted",WeaponEquipment59.Submits==0);
Check("popup cannot report cancelled load",
    !WeaponEquipment59.TryReadPopupWeapon(pawn,out _,out bool reloading)||!reloading);
Check("next figure pass rebuilds without old reload part",!WeaponEquipment59.Resample(frame)&&WeaponEquipment59.Builds==captures+1);
Check("hand ownership follows cancellation",!WeaponEquipment59.OwnsCarried(frame,default));
driver.ended=false;
Check("same-frame restart reacquires the same ammo",WeaponEquipment59.Resample(frame)&&WeaponEquipment59.OwnsCarried(frame,default));
WeaponEquipment59.NextCapture();int before=WeaponEquipment59.Submits;
Check("current modern receipt is issued",WeaponEquipment59.ModernSubmits(pawn)&&WeaponEquipment59.Submits==before+1);
driver.ended=true;
Check("already submitted pass cannot draw the weapon twice",WeaponEquipment59.ModernSubmits(pawn)&&WeaponEquipment59.Submits==before+1);
WeaponEquipment59.NextCapture();
Check("fresh capture cannot reuse old receipt for cancelled pose",!WeaponEquipment59.ModernSubmits(pawn)&&WeaponEquipment59.Submits==before+1);
var external=new Thing{def=new(){defName="provider-fixture"}};
var externalInput=new WeaponReloadState59(WeaponReloadPhase59.Active,.35f,"load",ammo);
int reads=0;
WeaponReloadAnimations59.Register(external.def.defName,"extension",(owner,item)=>{reads++;return externalInput;});
pawn.equipment.Primary=external;
int sampled=reads;
Check("external source sampled once while building a pose",WeaponEquipment59.Resample(frame)&&reads==sampled+1);
Check("external active load owns the carried item",WeaponEquipment59.OwnsCarried(frame,default));
externalInput=externalInput with {UseWeaponVisuals=false};
Check("external withdrawal is respected before another figure pass",WeaponEquipment59.CarrierUsesNative(pawn));
Check("external withdrawal rebuilds while job, item and clocks match",!WeaponEquipment59.Resample(frame));
externalInput=externalInput with {UseWeaponVisuals=true};
Check("re-enabled provider reacquires the load",WeaponEquipment59.Resample(frame));
pawn.carryTracker.CarriedThing=new ComparableAmmo{def=ammoDef};
Check("changing only the carried instance updates mesh visibility",!WeaponEquipment59.Resample(frame));
pawn.carryTracker.CarriedThing=ammo;
Check("restoring the expected instance reacquires the load",WeaponEquipment59.Resample(frame));
frame.Lying=true;
Check("same-frame lying pass cannot reuse a standing load",!WeaponEquipment59.Resample(frame));
frame.Lying=false;
Check("standing pass may reacquire after posture changes",WeaponEquipment59.Resample(frame));
Check("paused frame did not advance",Time.frameCount==23&&Find.TickManager.TicksGame==750&&BodyPartMotion.Clock==750);

// A read-only external provider may update animation progress independently of the
// simulation tick. The accepted pose supplies one set of transforms per frame.
var sliding=new Thing{def=new(){defName="smooth-provider"}};
float progress=.80f;
string stage="load";
bool changingProgress=true;
WeaponReloadAnimations59.Register(sliding.def.defName,"smooth-extension",(owner,item)=>{
    if(changingProgress)progress+=.002f;
    return new WeaponReloadState59(WeaponReloadPhase59.Active,progress,stage,ammo);
});
pawn.equipment.Primary=sliding;
WeaponEquipment59.NextCapture();
Check("continuously sampled provider produces an intermediate pose",WeaponEquipment59.Resample(frame)&&
    WeaponEquipment59.Geometry(pawn).Blend is >0 and <1);
WeaponEquipment59.ClaimHands(pawn);
var geometry=WeaponEquipment59.Geometry(pawn);
captures=WeaponEquipment59.Builds;
before=WeaponEquipment59.Submits;
Check("progress-only change preserves new submission and claimed hand weights",
    WeaponEquipment59.ModernSubmits(pawn)&&WeaponEquipment59.Submits==before+1&&
    WeaponEquipment59.GripWeights(pawn)==(.4f,.6f));
Check("hand and weapon geometry share one continuous sample within a render frame",
    WeaponEquipment59.OwnsCarried(frame,default)&&WeaponEquipment59.Builds==captures&&
    WeaponEquipment59.Geometry(pawn)==geometry);
captures=WeaponEquipment59.Builds;
Time.frameCount++;
WeaponEquipment59.NextCapture();
bool drew=WeaponEquipment59.Resample(frame);
var fresh=WeaponEquipment59.Geometry(pawn);
Check("next render frame samples later progress and preserves partial easing",drew&&
    WeaponEquipment59.Builds==captures+1&&fresh.Progress>geometry.Progress&&
    fresh.Blend>geometry.Blend&&fresh.Blend<1&&Find.TickManager.TicksGame==750);
changingProgress=false;
stage="seat";
before=WeaponEquipment59.Submits;
Check("stage label alone does not withdraw an otherwise owned submitted pose",
    WeaponEquipment59.ModernSubmits(pawn)&&WeaponEquipment59.Submits==before+1);
return failures==0?0:1;
