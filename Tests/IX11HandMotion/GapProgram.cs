using IsoRim;
using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

var fit=new HandPlacement.Result(new(-.14f,.5f,0),new(.14f,.5f,0),default,default,false,0,0,0,[]) {
    MotionLeft=new(-.20f,.51f,.02f),MotionRight=new(.20f,.51f,.02f),
    MotionScale=new(1,1,1),TransitLeftX=-.14f,TransitRightX=.14f
};
(float Weight,float Phase,Vector3 Left,Vector3 Right) Walk(int start,double gap){
    var pawnFrame=new FigureFrame();
    Find.TickManager=new(){TicksGame=start};
    Time.realtimeSinceStartupAsDouble=0;
    Animals.Amount=0; Animals.Phase=0;
    HandMotion.Sample(pawnFrame,fit,0,out _,out _);
    // A second visible pawn observes the integer tick before this pawn returns to the camera.
    int whole=(int)Math.Floor(gap);
    Find.TickManager.TicksGame+=whole;
    Time.realtimeSinceStartupAsDouble=whole/60d;
    HandMotion.Sample(new FigureFrame(),fit,0,out _,out _);
    Time.realtimeSinceStartupAsDouble=gap/60d;
    pawnFrame.Pawn.pather.Moving=true; Animals.Amount=1; Animals.Phase=.8f;
    HandMotion.Sample(pawnFrame,fit,0,out var left,out var right);
    return (HandMotion.LastMove,HandMotion.LastHandPhase,left,right);
}
int failed=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;}
double[] gaps=[29,29.875,30,30.125,31];
foreach(var gap in gaps){
    var reference=Walk(0,gap);
    var weight=gap>30?1:1-MathF.Exp(-(float)(gap/60)*5f);
    Check($"reference gait at gap {gap} follows its easing or reset",reference.Weight==weight);
    foreach(var start in new[]{466,479,1<<24}){
        var actual=Walk(start,gap);
        Console.WriteLine($"start={start} gap={gap} weight={actual.Weight:R} phase={actual.Phase:R} left={actual.Left} right={actual.Right}");
        Check($"gait and both hands at {start} after {gap} ticks match the reference",actual==reference);
    }
}
return failed==0?0:1;
