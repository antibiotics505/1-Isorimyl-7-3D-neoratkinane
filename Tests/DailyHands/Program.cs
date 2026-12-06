using Fixture;

var failures=0;
void Check(string name,bool pass){Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");if(!pass)failures++;}
var fit=new HandPlacement.Result();
var p=new Pawn{Spawned=true,thingIDNumber=3};
var frame=new FigureFrame{Pawn=p};
var a=new Thing(); var b=new Thing();
Vector3 hold=default;
Vector3 leftStart=new(-.4f,.2f,0),rightStart=new(.4f,.2f,0);
Vector3 left,right;
bool Sample(DailyHands.Act act){
    left=leftStart;right=rightStart;
    return DailyHands.Apply(frame,fit,Matrix4x4.identity,act,false,ref left,ref right);
}
bool Anchor()=>DailyHands.HeldAnchor(p,ref hold);
Find.TickManager.TicksGame=731; Time.frameCount=45; BodyPartMotion.Clock=731;
p.carryTracker.CarriedThing=a;
Sample(DailyHands.Act.Read);
Check("current owner can claim its anchor",Anchor());
p.carryTracker.CarriedThing=b;
Check("same-frame replacement cannot consume old anchor",!Anchor());
p.carryTracker.CarriedThing=null;
Check("released item cannot claim",!Anchor());
p.carryTracker.CarriedThing=a;
p.jobs.curDriver.CurToilIndex++;
Check("same-driver toil change invalidates hold",!Anchor());
p.jobs.curDriver.CurToilIndex--;
p.jobs.curDriver=new JobDriver();
Check("replacement driver invalidates hold",!Anchor());
Sample(DailyHands.Act.Read);
Check("new driver can establish a fresh hold",Anchor());
Sample(DailyHands.Act.None);
Check("second draw without an action withdraws old hold",!Anchor());
Sample(DailyHands.Act.Read);
Time.frameCount++;
Check("past-frame hold is ineligible",!Anchor());
return failures==0?0:1;
