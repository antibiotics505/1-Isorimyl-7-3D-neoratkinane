using RatkinFacePlaybackTest;

int failures=0;
void Check(string name,bool pass) {
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failures++;
}
Sample Draw(FigureFrame frame) {
    var centres=new List<(int,Vector3)>();
    Graphics.OnSubmit=(mesh,point)=>centres.Add((mesh,point));
    HandPoses.Draw(frame,Matrix4x4.identity,new MaterialPropertyBlock());
    if(centres.Count!=2||centres[0].Item1!=0||centres[1].Item1!=2)
        throw new InvalidOperationException("Expected two submitted skin meshes");
    Vector3 hold=default;
    bool anchor=CarryWearHands.CarriedAnchor(frame.Pawn,ref hold);
    return new(CarryWearHands.LastWeight,centres[0].Item2,centres[1].Item2,anchor,hold);
}
FigureFrame Begin(int start) {
    Find.TickManager=new(){TicksGame=start,Paused=false};
    Time.realtimeSinceStartupAsDouble=0;
    var f=new FigureFrame();
    var p=f.Pawn;
    p.Spawned=true;
    p.pather.Moving=true;p.CurJobDef=JobDefOf.HaulToCell;p.CurJob=new();
    p.CurJob.targetA.Thing=new Thing{Spawned=true,DrawPos=new(0,0,1.40f),Position=new(1,0),
        Graphic=new Graphic{Material=new SpriteSolids.Solid()}};
    p.CurJob.targetB.Cell=new(5,0);p.jobs.curDriver=new(){pawn=p};
    return f;
}
(Sample[] approach,Sample paused,Sample resume,Sample attached,Sample held,Sample cancelled,Sample transfer,bool staleAnchor) Trace(int start){
    var frame=Begin(start);
    var p=frame.Pawn;
    var approach=new List<Sample>{Draw(frame)};
    foreach(double elapsed in new[]{.5,1d,2d}){
        Time.frameCount++;
        Find.TickManager.TicksGame=start+(int)elapsed;Time.realtimeSinceStartupAsDouble=elapsed/60;
        approach.Add(Draw(frame));
    }
    Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=30;Time.frameCount++;
    var paused=Draw(frame);
    Find.TickManager.Paused=false;Time.realtimeSinceStartupAsDouble+=20;Time.frameCount++;
    var resume=Draw(frame);
    var item=p.CurJob.targetA.Thing;
    item.Spawned=false;p.carryTracker.CarriedThing=item;
    var attached=Draw(frame);
    Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=90;Time.frameCount++;
    var held=Draw(frame);
    p.carryTracker.CarriedThing=null;p.CurJobDef=null;
    var cancelled=Draw(frame);
    p.carryTracker.CarriedThing=item;Draw(frame);
    p.MapHeld=new();
    Vector3 previous=default;
    bool stale=CarryWearHands.CarriedAnchor(p,ref previous);
    // The old item was unloaded on A. A new haul in B is already within reach,
    // but its floor item has not been picked up or had time to gain weight.
    p.carryTracker.CarriedThing=null;p.CurJobDef=JobDefOf.HaulToCell;
    p.CurJob.targetA.Thing=new Thing{Spawned=true,DrawPos=new(0,0,1.40f),Position=new(2,0),
        Graphic=new Graphic{Material=new SpriteSolids.Solid()}};
    Find.TickManager.Paused=false;
    return (approach.ToArray(),paused,resume,attached,held,cancelled,Draw(frame),stale);
}
static bool Near(float a,float b)=>MathF.Abs(a-b)<1e-6f;
static bool Close(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<1e-12f;
static bool Same(Sample a,Sample b)=>Near(a.Weight,b.Weight)&&Close(a.Left,b.Left)&&Close(a.Right,b.Right)&&
    a.Anchor==b.Anchor&&Close(a.Hold,b.Hold);

var young=Trace(466);
Check("young ground approach submits progressive hands without a cargo anchor",
    young.approach.All(x=>!x.Anchor)&&young.approach.Zip(young.approach.Skip(1)).All(
        x=>x.Second.Weight>x.First.Weight&&!Close(x.First.Left,x.Second.Left)&&!Close(x.First.Right,x.Second.Right)));
Check("young ground reach keeps its seven units per second at half, one and two ticks",
    new[]{.5f,1f,2f}.Select((ticks,i)=>Math.Abs(young.approach[i+1].Weight-7*ticks/60)<3e-6).All(ok=>ok));
foreach(int start in new[]{466,1<<24,(1<<25)+3}){
    var sample=start==466?young:Trace(start);
    Console.WriteLine($"start {start}, pickup weights {string.Join(", ",sample.approach.Select(x=>x.Weight.ToString("R")))}");
    string[] names={"half tick","one tick","two ticks"};
    for(int i=1;i<sample.approach.Length;i++){
        Check($"{start} {names[i-1]} ground reach matches young hand meshes and weight",Same(young.approach[i],sample.approach[i]));
    }
    Check($"{start} paused and first resumed approaches keep both meshes",Same(sample.approach[3],sample.paused)&&Same(sample.paused,sample.resume));
    Check($"{start} native pickup commits both hands and its live anchor on the same frame",
        sample.attached.Weight==1&&sample.attached.Anchor&&sample.attached.Hold.z>0&&sample.attached.Left.x<sample.attached.Right.x&&
        Close(sample.attached.Left,young.attached.Left)&&Close(sample.attached.Right,young.attached.Right)&&Close(sample.attached.Hold,young.attached.Hold));
    Check($"{start} paused held cargo stays put and its cancellation returns idle hands",
        Same(sample.held,sample.attached)&&Same(sample.cancelled,sample.approach[0]));
    Check($"{start} a new map rejects the old same-frame cargo anchor",!sample.staleAnchor);
    Check($"{start} destination first draw starts its own ground reach",Same(sample.transfer,young.approach[0]));
}
foreach(bool replace in new[]{false,true}){
    var frame=Begin(466);var idle=Draw(frame);
    Find.TickManager.TicksGame+=2;Time.frameCount++;
    var reach=Draw(frame);
    var pawn=frame.Pawn;
    pawn.carryTracker.CarriedThing=pawn.CurJob.targetA.Thing;
    var attached=Draw(frame);
    if(replace)Find.TickManager=new(){TicksGame=Find.TickManager.TicksGame,Paused=false};
    else Find.TickManager.TicksGame--;
    var native=new Vector3(6,.4f,9);
    var hold=native;
    bool used=CarryWearHands.CarriedAnchor(pawn,ref hold);
    Check((replace?"replacement manager":"rewound clock")+" cannot supply an old anchor before any new hand draw",
        attached.Anchor&&!used&&Close(hold,native));
    pawn.carryTracker.CarriedThing=null;
    var next=Draw(frame);
    Check((replace?"replacement manager":"rewound clock")+" first draw starts from unoccupied hands",
        reach.Weight>0&&Same(next,idle));
}
return failures==0?0:1;

record struct Sample(float Weight,Vector3 Left,Vector3 Right,bool Anchor,Vector3 Hold);
