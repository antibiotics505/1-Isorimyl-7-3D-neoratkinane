int failures=0;
void Check(string name,bool pass){
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failures++;
}
static bool NativeRan(Pawn pawn,Model model){
    DynamicModels.Drawn.Clear();
    WorkToolHands.Finish(pawn,model);
    return DynamicModels.Drawn.SequenceEqual(new[]{model});
}
Time.frameCount=80; Find.TickManager.TicksGame=720;
var craft=new Model("first host tool");
var mine=new Model("second host tool");
var a=new Pawn();var b=new Pawn();
var frameA=new FigureFrame(a);var frameB=new FigureFrame(b);

WorkToolHands.Offer(a,craft);
DailyHands.Attach(a,frameA,.4f);
Check("approaching a daily grip keeps the native draw",frameA.Attached.Count==0&&NativeRan(a,craft));
WorkToolHands.Offer(a,craft);
DailyHands.Attach(a,frameA,1);
Check("committed daily attachment replaces its matching draw",frameA.Attached.SequenceEqual(new[]{craft})&&!NativeRan(a,craft));

a.jobs.curDriver=new JobDriver_Mine();
WorkToolHands.Offer(a,mine);
WorkToolHands.Attach(frameA,.4f);
Check("new work offer can draw natively during its approach",frameA.Attached.Count==1&&NativeRan(a,mine));
WorkToolHands.Offer(a,mine);
WorkToolHands.Attach(frameA,1);
Check("committed work attachment replaces its matching draw",frameA.Attached.SequenceEqual(new[]{craft,mine})&&!NativeRan(a,mine));
a.InScope=false;
WorkToolHands.Offer(a,mine);
Check("same-model host-only pass draws its native tool",NativeRan(a,mine));
a.InScope=true;

WorkToolHands.Offer(b,craft);DailyHands.Attach(b,frameB,1);
WorkToolHands.Offer(a,mine);
Check("another actor keeps its own committed ticket",!NativeRan(b,craft));
WorkToolHands.Offer(b,null);
DailyHands.Attach(b,frameB,1);
Check("withdrawn daily offer cannot attach the previous model",frameB.Attached.SequenceEqual(new[]{craft}));
Check("withdrawn daily offer clears the native suppression",!DailyHands.ReplacedTool(b));
WorkToolHands.Offer(b,mine);DailyHands.Attach(b,frameB,1);
Check("new daily offer can attach the replacement model",frameB.Attached.Last()==mine&&!NativeRan(b,mine));
Time.frameCount++;
WorkToolHands.Offer(b,null);
Check("next-frame pass retains native fallback",NativeRan(b,mine)&&Find.TickManager.TicksGame==720);
return failures==0?0:1;
