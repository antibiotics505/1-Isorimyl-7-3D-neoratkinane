using N=System.Numerics;

int failed=0;
void Check(string name,bool pass){
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failed++;
}
N.Vector3 Draw(FigureFrame f,float x,float yaw) {
    f.Body=Matrix4x4.Translate(new(x,0,0));f.Yaw=yaw;
    ElasticMotion52.Begin(f);
    return HairMotionRuntime.Figure(f,f.Body);
}
N.Vector3[] Walk(int start){
    var f=new FigureFrame();f.Pawn.pather.Moving=true;
    Find.TickManager=new(){TicksGame=start};Time.realtimeSinceStartupAsDouble=0;
    var samples=new List<N.Vector3>{Draw(f,0,0)};
    for(int i=1;i<=7;i++){
        Find.TickManager.TicksGame++;Time.frameCount++;Time.realtimeSinceStartupAsDouble=i/60d;
        samples.Add(Draw(f,i*.04f,i*3));
        Time.frameCount++;Time.realtimeSinceStartupAsDouble+=(.375/60d);
        samples.Add(Draw(f,i*.04f+.006f,i*3+1));
    }
    return samples.ToArray();
}
var young=Walk(120);
Check("moving and turning the head drives translation and twist at the first tick",young[1].X!=0&&young[1].Z!=0&&young[2]!=young[1]);
foreach(int start in new[]{(1<<24)-3,1<<24,(1<<29)+1}){
    var late=Walk(start);
    Check($"hair translation and twist follow the same tick and fraction from {start}",
          late.Zip(young,N.Vector3.Distance).Max()<1e-6f);
}
foreach(bool load in new[]{false,true}){
    int tick=1<<24;Find.TickManager=new(){TicksGame=tick};var f=new FigureFrame();
    Draw(f,0,0);Find.TickManager.TicksGame+=4;Time.frameCount++;
    var live=Draw(f,.09f,18);Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=25;
    var frozen=Draw(f,.09f,18);
    if(load)Find.TickManager=new(){TicksGame=tick+4,Paused=true};
    else f.Pawn.MapHeld=new();
    Check((load?"load":"map transfer")+" freezes a moving sample then starts with the destination head",
          live!=N.Vector3.Zero&&frozen==live&&Draw(f,.18f,24)==N.Vector3.Zero);
}
return failed==0?0:1;
