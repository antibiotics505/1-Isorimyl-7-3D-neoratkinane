using RatkinFacePlaybackTest;

int failures=0;
void Check(string name,bool pass){
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failures++;
}
var idleLeft=new Vector3(-.4f,.2f,0);
var idleRight=new Vector3(.4f,.2f,0);
var grip=new Vector3(.17f,.62f,.31f);
var primary=new Thing();
var fit=new HandPlacement.Result();
bool Same(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<.000001f;
FigureFrame Begin(){
    var f=new FigureFrame();
    var p=f.Pawn;
    var load=new Thing{Spawned=true,Position=new(1,0),DrawPos=new(0,0,1.5f),
        Graphic=new Graphic{Material=new SpriteSolids.Solid()}};
    p.CurJob=new Job();p.CurJob.targetA.Thing=load;p.CurJob.targetB.Cell=new(4,0);
    p.CurJobDef=JobDefOf.HaulToCell;p.pather.Moving=true;p.jobs.curDriver=new JobDriver{pawn=p};
    Find.TickManager.Paused=false;
    Draw(f);
    Find.TickManager.TicksGame+=4;Time.frameCount++;
    return f;
}
(float Weight,Vector3 Left,Vector3 Right,bool Gripped,bool Anchor) Draw(FigureFrame f,bool offer=false){
    Vector3 left=idleLeft,right=idleRight,anchor=default;
    EquipmentHands.Resolve=(actor,body)=>offer?new(primary,null,new EquipmentGrip(grip,default)):default;
    CarryWearHands.Apply(f,fit,Matrix4x4.identity,ref left,ref right,false);
    EquipmentHands.Apply(f,Matrix4x4.identity,ref left,ref right,out _,out bool rightHeld);
    return (CarryWearHands.LastWeight,left,right,rightHeld,CarryWearHands.CarriedAnchor(f.Pawn,ref anchor));
}
foreach(string cancellation in new[]{"job replaced","target despawned"}){
    var f=Begin();var reach=Draw(f,true);
    Check(cancellation+" approach blends before native pickup",reach.Weight is >0 and <1&&!reach.Anchor&&!reach.Gripped&&!Same(reach.Right,idleRight));
    Find.TickManager.Paused=true;
    var held=Draw(f,true);
    Check(cancellation+" unchanged paused approach keeps its hands",held.Weight==reach.Weight&&!held.Gripped&&Same(held.Right,reach.Right));
    if(cancellation=="job replaced"){f.Pawn.CurJobDef=new object();f.Pawn.CurJob=new Job();}
    else f.Pawn.CurJob.targetA.Thing.Spawned=false;
    var idle=Draw(f);
    Check(cancellation+" cancelled paused approach releases its hand positions",Same(idle.Left,idleLeft)&&Same(idle.Right,idleRight)&&!idle.Anchor);
    var next=Draw(f,true);
    Check(cancellation+" replacement receives its physical grip on the same tick",next.Gripped&&Same(next.Right,grip));
    Time.frameCount++;
    next=Draw(f,true);
    Check(cancellation+" repeated paused draw keeps the new grip",next.Gripped&&Same(next.Right,grip));
}

var running=Begin();var approach=Draw(running);
running.Pawn.CurJobDef=null;running.Pawn.CurJob=null;Find.TickManager.TicksGame++;Time.frameCount++;
var easing=Draw(running);
Check("running cancellation preserves the ordinary return",easing.Weight>0&&easing.Weight<approach.Weight&&!easing.Anchor&&!Same(easing.Right,idleRight));
Find.TickManager.TicksGame+=9;Time.frameCount++;
var ended=Draw(running,true);
Check("running return finishes normally",ended.Gripped&&Same(ended.Right,grip));
var pickup=Begin();Draw(pickup);Find.TickManager.Paused=true;
pickup.Pawn.carryTracker.CarriedThing=pickup.Pawn.CurJob.targetA.Thing;
var committed=Draw(pickup,true);
Check("paused native pickup commits cargo and preserves its support",committed.Anchor&&!committed.Gripped&&committed.Weight==1);
return failures==0?0:1;
