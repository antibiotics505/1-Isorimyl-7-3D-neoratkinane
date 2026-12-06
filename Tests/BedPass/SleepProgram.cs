int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
var f=new FigureFrame();
var driver=f.Pawn.jobs.curDriver;
driver.asleep=false;
var identity=Matrix4x4.identity;
(float Roll,float Head) Draw(int tick){
    Find.TickManager.TicksGame=tick;
    Time.frameCount++;
    PlaybackMod.Draw(f);
    var direction=BedRest.Head(f.Pawn,identity).MultiplyVector(Vector3.forward);
    return (BedRest.AngleFor(f.Pawn),MathF.Atan2(direction.x,direction.z)/Mathf.Deg2Rad);
}
bool Near(float a,float b)=>MathF.Abs(a-b)<.0001f;
bool Neutral((float Roll,float Head) sample)=>Near(sample.Roll,0)&&Near(sample.Head,0);
int now=150;
Check("new awake patient starts level",Neutral(Draw(now)));
(float Roll,float Head) settled=default;
for(int elapsed=0;elapsed<2000;elapsed++){
    settled=Draw(++now);
    if(MathF.Abs(settled.Roll)>5&&MathF.Abs(settled.Head)>.75f)break;
}
Check("awake resting adjustment reaches the rendered body and head",MathF.Abs(settled.Roll)>5&&MathF.Abs(settled.Head)>.75f);
var held=Draw(now);
Check("paused awake repaint preserves the observed resting pose",held==settled);
driver.asleep=true;
var entered=Draw(now);
Check("entering sleep on a frozen tick preserves the outgoing body and head",entered==held);
Check("repeat paused entry holds the displayed pose",Draw(now)==entered);
var easing=Draw(now+1);
Check("the first advancing sleep tick settles both angles toward level",
    MathF.Abs(easing.Roll)<MathF.Abs(settled.Roll)&&MathF.Abs(easing.Roll)>0&&
    MathF.Abs(easing.Head)<MathF.Abs(settled.Head)&&MathF.Abs(easing.Head)>0);
var neutral=Draw(now+65);
Console.WriteLine($"awake body/head {settled.Roll:F3}/{settled.Head:F3}, sleep entry {entered.Roll:F3}/{entered.Head:F3}, settled {neutral.Roll:F3}/{neutral.Head:F3}");
Check("the initial quiet sleep phase settles its previous head lead",Neutral(neutral));
Check("paused quiet sleep holds the neutral head and body",Neutral(Draw(now+65)));
Check("the middle of quiet sleep has no old head offset",Neutral(Draw(now+250)));
bool turned=false;
int turnTick=0;
for(int elapsed=300;elapsed<900;elapsed++){
    var sample=Draw(now+elapsed);
    if(MathF.Abs(sample.Roll)>5&&MathF.Abs(sample.Head)>6){
        turnTick=now+elapsed;
        turned=Draw(turnTick)==sample;
        break;
    }
}
Check("a later genuine sleeping turn still moves and can hold on pause",turned);
if(!turned)throw new Exception("No qualifying native turn");
driver.asleep=false;
var waking=Draw(turnTick+1);
Check("a brief wake blends out a running turn",MathF.Abs(waking.Head)>5);
driver.asleep=true;
var backToSleep=Draw(turnTick+66);
Console.WriteLine($"brief wake head {waking.Head:F3}, next sleep {backToSleep.Head:F3}");
// This draw starts a new initial sleep interval. Later ticks still belong to it.
Check("resuming sleep after a brief wake clears the prior turn",Neutral(Draw(turnTick+140)));
return failures==0?0:1;
