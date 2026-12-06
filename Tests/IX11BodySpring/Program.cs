using RatkinFacePlaybackTest;
using Verse;
using UnityEngine;

int failed=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;
}
void Draw(FigureFrame frame,float x,bool newFrame=true){
    if(newFrame)Time.frameCount++;
    frame.Body=Matrix4x4.Translate(x);
    BreastMotion54.Begin(frame);
}
(float left,long solves)[] Walk(int tick,int quality){
    var frame=new FigureFrame();
    Find.TickManager=new(){TicksGame=tick};Time.realtimeSinceStartupAsDouble=0;BreastMotion54.Quality=quality;
    long initial=BreastMotion54.Solves;
    Draw(frame,0);
    var samples=new List<(float,long)>();
    for(int i=1;i<=4;i++){
        Find.TickManager.TicksGame=tick+i;
        Time.realtimeSinceStartupAsDouble=i/60d;
        Draw(frame,.04f*i);
        samples.Add((BreastMotion54.Left(frame.Pawn).x,BreastMotion54.Solves-initial));
    }
    return samples.ToArray();
}
foreach(int quality in new[]{2,3}){
    var young=Walk(0,quality);
    Check($"LOD {quality} keeps its authored solver rate and visible inertia",
        young[^1].solves==(quality==3?4:2)&&young[^1].left<0);
    foreach(int start in new[]{(1<<24)-2,1<<24,(1<<25)+3}){
        var old=Walk(start,quality);
        Console.WriteLine(FormattableString.Invariant($"LOD {quality}, tick {start}: solves {old[0].solves}/{old[^1].solves}, final left {old[^1].left:R}, young {young[^1].left:R}"));
        Check($"LOD {quality} preserves every spring step and displayed sample from tick {start}",
            young.Zip(old).All(pair=>pair.First.solves==pair.Second.solves&&Math.Abs(pair.First.left-pair.Second.left)<1e-7f));
    }
}
BreastMotion54.Quality=3;var live=new FigureFrame();int late=1<<24;
Find.TickManager=new(){TicksGame=late};
Draw(live,0);
for(int i=1;i<=4;i++){Find.TickManager.TicksGame++;Draw(live,.04f*i);}
float held=BreastMotion54.Left(live.Pawn).x;
long solves=BreastMotion54.Solves;
Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=40;
Draw(live,.16f);Time.realtimeSinceStartupAsDouble+=60;Draw(live,.16f);
Check("paused redisplay holds the moving sample without another integration",held!=0&&BreastMotion54.Left(live.Pawn).x==held&&BreastMotion54.Solves==solves);
Find.TickManager.Paused=false;Draw(live,.16f);
Check("first resumed draw excludes paused wall time",BreastMotion54.Left(live.Pawn).x==held&&BreastMotion54.Solves==solves);
long resets=BreastMotion54.Resets;
live.Pawn.MapHeld=new(){uniqueID=1};
Draw(live,.16f,false);
Check("a same-frame destination map starts at its rest pose",BreastMotion54.Resets==resets+1&&BreastMotion54.Left(live.Pawn).x==0);
resets=BreastMotion54.Resets;Draw(live,.16f,false);
Check("a normal second pass in the same frame does not integrate twice",BreastMotion54.Resets==resets&&BreastMotion54.Solves==solves);
Find.TickManager=new(){TicksGame=Find.TickManager.TicksGame};
Draw(live,.16f,false);
Check("same-tick load starts a fresh owner on its first render",BreastMotion54.Resets==resets+1);
Find.TickManager.TicksGame--;resets=BreastMotion54.Resets;
Draw(live,.16f);
Check("one backward late tick starts a fresh baseline",BreastMotion54.Resets==resets+1&&BreastMotion54.Solves==solves);
return failed==0?0:1;
