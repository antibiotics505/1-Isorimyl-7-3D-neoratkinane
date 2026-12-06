int failed=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;}
bool Near(float a,float b)=>Math.Abs(a-b)<2e-6f;
void TimeAt(int tick,double real){
    Find.TickManager.TicksGame=tick;Time.realtimeSinceStartupAsDouble=real;Time.frameCount++;
}
FigureFrame Start(int tick){
    Find.TickManager=new();TimeAt(tick,0);
    return new(){Body=Matrix4x4.identity};
}
float Draw(FigureFrame f,float x=0){
    f.Body=Matrix4x4.Translate(new(x,0,0));f.Pawn.DrawPos=new(x,0,0);
    ElasticMotion52.Begin(f);return ElasticMotion52.Current.x;
}
float[] Walk(int start){
    var f=Start(start);var samples=new List<float>{Draw(f)};
    for(int i=1;i<=7;i++){
        TimeAt(start+i,(double)i/60);
        samples.Add(Draw(f,.025f*i));
        TimeAt(start+i,(i+.375)/60);
        samples.Add(Draw(f,.025f*i+.008f));
    }
    return samples.ToArray();
}

var young=Walk(120);
Check("a normal advancing figure has both tick and render-fraction responses",
    young[1]<0&&Math.Abs(young[2]-young[1])>.0001f);
foreach(int start in new[]{(1<<24)-3,1<<24,1<<29}){
    var body=Walk(start);
    Check("tick and fractional figure samples match young motion from "+start,body.Zip(young,Near).All(x=>x));
}

// Force a real prior pulse on both source versions before checking a frozen pass.
int old=1<<24;
var actor=Start(old);Draw(actor);
TimeAt(old+4,4.0/60);var active=Draw(actor,.09f);
Find.TickManager.Paused=true;TimeAt(old+4,12);var still=Draw(actor,.09f);
TimeAt(old+4,70);
Check("a paused old-save body holds nonzero motion across elapsed wall time",active!=0&&still==active&&Draw(actor,.09f)==active);
Find.TickManager.Paused=false;TimeAt(old+4,120);
Check("the first resumed draw consumes no wall-clock pause",Draw(actor,.09f)==active);
TimeAt(old+5,120+1.0/60);
Check("the first real tick after resuming changes the pose",Draw(actor,.12f)!=active);

actor=Start(old);Draw(actor);ElasticMotionInput.SubmitPose(actor.Pawn,new(0,.2f,0),true);Draw(actor);
Check("an adapter pose is accepted on its own figure sample",Near(ElasticMotion52.PoseHeight,.2f));
TimeAt(old+1,1.0/60);Draw(actor);
Check("an adapter pose expires on the next long-save tick",ElasticMotion52.PoseHeight==0);

foreach(bool load in new[]{false,true}){
    actor=Start(old);Draw(actor);
    TimeAt(old+4,4.0/60);ElasticMotionInput.SubmitPose(actor.Pawn,new(0,.2f,0),false);
    Draw(actor,.09f);
    if(load)Find.TickManager=new(){TicksGame=old+4};else actor.Pawn.MapHeld=new();
    TimeAt(old+4,4.0/60);
    var first=Draw(actor,.1f);string label=load?"loaded game at the same tick":"new map on the same pawn";
    Check(label+" starts with the native root and a neutral response",first==0&&ElasticMotion52.PoseHeight==0);
    ElasticMotionInput.SubmitPose(actor.Pawn,new(0,.12f,0),true);Draw(actor);
    Check(label+" can publish its own same-tick pose",Near(ElasticMotion52.PoseHeight,.12f));
}

float[] Idle(int start){
    var actor=Start(start);var track=new float[540];
    for(int i=0;i<track.Length;i++){
        TimeAt(start+i,i/60.0);track[i]=Draw(actor);
    }
    return track;
}
var pulse=Idle(120);var oldPulse=Idle(old);
Check("a quiet young actor reaches a visible idle pulse",pulse.Any(x=>Math.Abs(x)>.02f));
Check("old-save idle timing and waveform match the ordinary pulse",oldPulse.Zip(pulse,Near).All(x=>x));
return failed==0?0:1;
