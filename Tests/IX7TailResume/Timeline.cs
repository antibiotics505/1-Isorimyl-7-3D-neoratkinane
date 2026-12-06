int failed=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;
}
void Tick(int tick){
    Find.TickManager.TicksGame=tick;Time.frameCount++;
    Time.realtimeSinceStartupAsDouble+=1d/60;
}
void SourceWindow(int start){
    Find.TickManager=new();Tick(start);
    var pawn=new Pawn();BodyPartMotion.SetEvaluator(start,4);
    var first=BodyPartMotion.Read(pawn,2);
    int calls=BodyPartMotion.CalledTicks.Count;
    Tick(start+1);
    float next=BodyPartMotion.Read(pawn,2).Angle;
    Time.realtimeSinceStartupAsDouble+=.5/60;
    float half=BodyPartMotion.Read(pawn,2).Angle;
    Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=20;
    float paused=BodyPartMotion.Read(pawn,2).Angle;
    Check($"optional evaluator uses the true one-tick position at {start}",first.Angle==0&&next==1);
    Check($"interpolation keeps half a tick at {start}",Math.Abs(half-1.5f)<.00001f);
    Check($"pausing preserves the sampled fraction at {start}",half==paused);
    Check($"drawing inside an interval reuses its evaluated endpoints at {start}",BodyPartMotion.CalledTicks.Count==calls);
    Find.TickManager.Paused=false;Tick(start+4);BodyPartMotion.Read(pawn,2);
    Check($"the next interval samples only its new integer endpoint at {start}",
        BodyPartMotion.CalledTicks.Skip(calls).SequenceEqual(Enumerable.Repeat(start+8,4)));
}
foreach(int start in new[]{120,(1<<24)-4,1<<24,(1<<24)+4})SourceWindow(start);

// Include the final partial interval of the optional evaluator's signed-int contract.
Find.TickManager=new();Tick(int.MaxValue-1);
BodyPartMotion.SetEvaluator(int.MaxValue-3,4);
var finalPawn=new Pawn();
float finalMinusOne=BodyPartMotion.Read(finalPawn,2).Angle;
Tick(int.MaxValue);
float finalValue=BodyPartMotion.Read(finalPawn,2).Angle;
Check("the final interval never calls the source with a wrapped tick",
    BodyPartMotion.CalledTicks.All(t=>t>=0)&&finalMinusOne==2&&finalValue==3);

var continuing=new Pawn();Tick(100);BodyPartMotion.SetEvaluator(100,4);BodyPartMotion.Read(continuing,2);
BodyPartMotion.CalledTicks.Clear();continuing.MapHeld=new();BodyPartMotion.Read(continuing,2);
Check("a map transfer samples fresh endpoints inside the same interval",BodyPartMotion.CalledTicks.Count==8);
BodyPartMotion.CalledTicks.Clear();Find.TickManager=new(){TicksGame=100};BodyPartMotion.Read(continuing,2);
Check("a same-number clock replacement samples fresh endpoints",BodyPartMotion.CalledTicks.Count==8);

TailRuntime.LoadTestMesh();
(List<Vector3> Tips,List<int> Uploads) DrawWalk(int start,int distance){
    Current.Game=new();Find.TickManager=new();Find.CameraDriver.RootSize=distance;
    var f=new FigureFrame{Pawn=new Pawn{thingIDNumber=5}};f.Pawn.pather.Moving=true;
    BodyPartMotion.SetEvaluator(start,4,neutral:true);
    var tips=new List<Vector3>();var uploads=new List<int>();
    for(int i=0;i<19;i++){
        Tick(start+i);f.Pawn.DrawPos=new(i*.07f,0,0);f.Yaw=i*3;
        int before=TailRuntime.MeshUpdates;
        TailRuntime.Draw(f,new(true),null,new(),new(),false);
        tips.Add(ElasticMotion52.Submitted.vertices[2]);uploads.Add(TailRuntime.MeshUpdates-before);
    }
    return (tips,uploads);
}
foreach(int distance in new[]{1,4,7}){
    var young=DrawWalk(120,distance);var late=DrawWalk((1<<24)+120,distance);
    Check($"camera size {distance} has a visibly moving tail",young.Tips.Any(p=>(p-Vector3.forward).magnitude>.001f));
    Check($"camera size {distance} preserves per-tick vertices in the late save",
        young.Tips.Zip(late.Tips,(a,b)=>(a-b).magnitude).Max()<.000001f);
    Check($"camera size {distance} keeps the same staggered upload ticks",young.Uploads.SequenceEqual(late.Uploads));
}
return failed==0?0:1;
