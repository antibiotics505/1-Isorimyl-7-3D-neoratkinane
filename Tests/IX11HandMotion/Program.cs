using IsoRim;
using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

int failed=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;}
var fit=new HandPlacement.Result(new(-.14f,.5f,0),new(.14f,.5f,0),default,default,false,0,0,0,[]) {
    MotionLeft=new(-.20f,.51f,.02f),MotionRight=new(.20f,.51f,.02f),
    MotionScale=new(1,1,1),TransitLeftX=-.14f,TransitRightX=.14f
};
(float move,float phase,Vector3 left,Vector3 right) Sample(FigureFrame frame){
    HandMotion.Sample(frame,fit,0,out var left,out var right);
    return (HandMotion.LastMove,HandMotion.LastHandPhase,left,right);
}
(float move,float phase,Vector3 left,Vector3 right)[] Stride(int tick){
    Find.TickManager=new(){TicksGame=tick};Time.realtimeSinceStartupAsDouble=0;
    var frame=new FigureFrame();Animals.Amount=0;Animals.Phase=0;Sample(frame);
    frame.Pawn.pather.Moving=true;Animals.Amount=1;
    var result=new List<(float,float,Vector3,Vector3)>();
    for(int i=1;i<=4;i++){
        Find.TickManager.TicksGame++;Time.realtimeSinceStartupAsDouble=i/60d;Animals.Phase=i*.25f;
        result.Add(Sample(frame));
    }
    Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=80;result.Add(Sample(frame));
    Find.TickManager.Paused=false;Time.realtimeSinceStartupAsDouble+=20;result.Add(Sample(frame));
    frame.Pawn.pather.Moving=false;Find.TickManager.TicksGame++;result.Add(Sample(frame));
    return result.ToArray();
}
static bool NearVector(Vector3 a,Vector3 b)=>Math.Abs(a.x-b.x)<1e-6&&Math.Abs(a.y-b.y)<1e-6&&Math.Abs(a.z-b.z)<1e-6;
var young=Stride(20);
Check("first walking tick starts both the native phase response and the hand travel",
    young[0].move>0&&young[0].phase>0&&young[0].left!=fit.SidesLeft&&young[0].right!=fit.SidesRight);
Check("paused redraw and resume hold the previous hand positions",young[3]==young[4]&&young[4]==young[5]);
Check("the first stopped tick eases out without a phase reset",young[6].move>0&&young[6].move<young[5].move&&young[6].phase==young[5].phase);
foreach(int tick in new[]{(1<<24)-2,1<<24,(1<<25)+3}){
    var old=Stride(tick);
    Console.WriteLine($"tick {tick} first move {old[0].move:R} phase {old[0].phase:R} left {old[0].left}");
    Check($"walking, pause and stop yield the same hand centres and phase at tick {tick}",
        young.Zip(old).All(pair=>Math.Abs(pair.First.move-pair.Second.move)<1e-6&&Math.Abs(pair.First.phase-pair.Second.phase)<1e-6
            &&NearVector(pair.First.left,pair.Second.left)&&NearVector(pair.First.right,pair.Second.right)));
}
return failed==0?0:1;
