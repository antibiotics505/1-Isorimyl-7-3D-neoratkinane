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
    DailyHands.BeginFigure(p);
    bool applied=DailyHands.Apply(frame,fit,Matrix4x4.identity,act,false,ref left,ref right);
    if(applied)DailyHands.ConfirmHold(p,3);
    return applied;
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
bool Near(Vector3 a,Vector3 b)=>(a-b).magnitude<1e-5f;
void Fresh() {
    p=new Pawn{Spawned=true,thingIDNumber=3};
    frame=new FigureFrame{Pawn=p};
    Find.TickManager.Paused=false;
    BodyPartMotion.Clock=Find.TickManager.TicksGame=800;
    Time.frameCount=60;
}
void Next(int ticks) {
    Time.frameCount++;
    Find.TickManager.TicksGame+=ticks;
    BodyPartMotion.Clock=Find.TickManager.TicksGame;
}
foreach(var act in new[]{DailyHands.Act.Read,DailyHands.Act.Offer}) {
    Fresh();
    p.carryTracker.CarriedThing=new Thing();
    bool FollowsHands() {
        bool middle=act==DailyHands.Act.Read;
        bool leadIsLeft=DailyHands.StyleFor(p,act)==1;
        var grip=middle?(left+right)*.5f:leadIsLeft?right:left;
        return Anchor()&&Near(hold,grip+Vector3.up*(fit.Radius*(middle?.5f:.8f)));
    }
    bool owns=Sample(act);
    Check($"{act} first draw publishes the actual hands",owns&&FollowsHands()&&Near(left,leftStart)&&Near(right,rightStart));
    Next(5);
    Sample(act);
    Check($"{act} anchor follows a partially blended pose",FollowsHands());
    var halfway=left;
    Next(7);
    Sample(act);
    Check($"{act} motion reaches its final contact",FollowsHands()&&!Near(halfway,left));
    p.carryTracker.CarriedThing=null;
    Find.TickManager.Paused=true;
    Check($"{act} paused cancellation releases the pose",!Sample(DailyHands.Act.None)&&Near(left,leftStart)&&Near(right,rightStart)&&!Anchor());
}
Fresh();
var passenger=new Pawn();
p.carryTracker.CarriedThing=passenger;
bool rescued=Sample(DailyHands.Act.Rescue);
Check("committed passenger has both support hands on the first draw",rescued&&Anchor()&&Near(hold,(left+right)*.5f+Vector3.up*(fit.Radius*.8f)));
Fresh();
p.carryTracker.CarriedThing=new Thing();
Sample(DailyHands.Act.Offer);
Next(12);
Sample(DailyHands.Act.Offer);
p.carryTracker.CarriedThing=null;
Next(1);
Check("running release retains the ordinary return gesture",Sample(DailyHands.Act.None)&&!Anchor()&&!Near(left,leftStart));
Fresh();
Check("uncommitted gesture starts from the previous hand pose",!Sample(DailyHands.Act.Pray)&&Near(left,leftStart));
DrawCases.Run(Check);
return failures==0?0:1;
