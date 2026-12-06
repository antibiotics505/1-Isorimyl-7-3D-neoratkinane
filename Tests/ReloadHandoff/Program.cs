using Fixture;
using static Fixture.ReloadTypes;

int failures = 0;
void Check(string name, bool pass) {
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
    if (!pass) failures++;
}

var ammoDef = new Def { defName="packet" };
var ammo = new Thing { def=ammoDef };
var weapon = new Thing {
    def=new() { defName="launcher" },
    Reloadable=new() { AmmoDef=ammoDef, BaseReloadTicks=60 }
};
var pawn = new Pawn { Spawned=true };
pawn.carryTracker.CarriedThing=ammo;
pawn.equipment.Primary=weapon;
pawn.CurJob=new Job { def=new() { defName="Reload" } };
pawn.CurJob.targetA.Thing=weapon;
var driver = new JobDriver_Reload {
    toil=new() { defaultCompleteMode=ToilCompleteMode.Delay, defaultDuration=60, debugName="Wait" },
    ticksLeftThisToil=30
};
pawn.jobs.curDriver=driver;
var frame = new FigureFrame { Pawn=pawn };
Time.frameCount=17;
Find.TickManager.TicksGame=450;
BodyPartMotion.Clock=450;

bool Route() {
    EquipmentHands.Visited=false;
    PlaybackMod.Draw(frame);
    return EquipmentHands.Visited;
}
void Advance() {
    Time.frameCount++;
    Find.TickManager.TicksGame++;
    BodyPartMotion.Clock++;
}

DailyHands.ObserveMedicalEvent(pawn);
Check("actual zero-work event remains selected during unlisted native reload toil",
    DailyHands.Select(pawn,driver.toil)==DailyHands.Act.Dose);
var load = WeaponReloadAnimations59.Read(pawn,weapon);
Check("native active load owns the exact carried round",
    load.Owner=="native:JobDriver_Reload" && load.State.Ammo==ammo && load.State.Progress==.5f);
Check("visible authored round qualifies at fixed frame", WeaponEquipment59.OwnsCarried(frame,default));

Route();
Advance();
Check("active reload routes to equipment grips despite residual daily event", Route());

WeaponEquipment59.ShowPart=false;
Route();
Advance();
Check("hidden round does not take over", !WeaponEquipment59.OwnsCarried(frame,default) && !Route());

WeaponEquipment59.ShowPart=true;
driver.toil.defaultDuration=10;
Check("collect stage leaves daily route",
    WeaponReloadAnimations59.Read(pawn,weapon).State.Phase==WeaponReloadPhase59.Started &&
    !WeaponEquipment59.OwnsCarried(frame,default) && !Route());

driver.toil.defaultDuration=60;
Find.TickManager.TicksGame+=35;
Time.frameCount++;
BodyPartMotion.Clock+=35;
Check("expired daily event absent", DailyHands.Select(pawn,driver.toil)==DailyHands.Act.None);
return failures == 0 ? 0 : 1;
