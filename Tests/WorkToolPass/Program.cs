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
if(args.Contains("--scope")){
    var p=new Pawn();var q=new Pawn();
    var other=new Model(craft.Name);
    foreach(bool daily in new[]{false,true}){
        string kind=daily?"daily":"work";
        p.jobs.curDriver=daily?new JobDriver():new JobDriver_CleanFilth();
        var frame=new FigureFrame(p);
        void Attach(float weight){
            if(daily)DailyHands.Attach(p,frame,weight);
            else WorkToolHands.Attach(frame,weight);
        }
        WorkToolHands.Draw(p,()=>{
            WorkToolHands.Offer(p,craft);Attach(1);
            Check(kind+" own completed replacement still hides native",!NativeRan(p,craft));
            Check(kind+" equal label different model retains native",NativeRan(p,other));
        });
        WorkToolHands.Draw(p,()=>{
            Attach(1);
            Check(kind+" skipped offer cannot resubmit previous tool",frame.Attached.Count==1);
            Check(kind+" skipped offer retains native in paused repaint",NativeRan(p,craft));
        });
        WorkToolHands.Draw(p,()=>{
            WorkToolHands.Offer(p,craft);Attach(1);
            try{
                WorkToolHands.Draw(q,()=>WorkToolHands.Draw(p,()=>{
                    Check(kind+" same pawn nested skip retains native",NativeRan(p,craft));
                    WorkToolHands.Offer(p,other);Attach(.4f);
                    Check(kind+" nested approach preserves native",NativeRan(p,other));
                    throw new InvalidOperationException();
                }));
            }catch(InvalidOperationException){}
            Check(kind+" outer completed claim survives nested fault",!NativeRan(p,craft));
        });
        WorkToolHands.Draw(p,()=>{
            WorkToolHands.Offer(p,craft);
            WorkToolHands.Draw(p,()=>{
                WorkToolHands.Offer(p,other);Attach(1);
                Check(kind+" inner committed offer has its own claim",!NativeRan(p,other));
            });
            Check(kind+" inner attachment grants no permission to outer",NativeRan(p,craft));
            Attach(1);
            Check(kind+" outer attachment resumes original model",ReferenceEquals(frame.Attached.Last(),craft)&&!NativeRan(p,craft));
        });
    }
    return failures==0?0:1;
}
if(!args.Contains("--rebind")){
    var mine=new Model("second host tool");
    var a=new Pawn();var b=new Pawn();
    var frameA=new FigureFrame(a);var frameB=new FigureFrame(b);

    WorkToolHands.Draw(a,()=>{
        WorkToolHands.Offer(a,craft);
        DailyHands.Attach(a,frameA,.4f);
        Check("approaching a daily grip keeps the native draw",frameA.Attached.Count==0&&NativeRan(a,craft));
    });
    WorkToolHands.Draw(a,()=>{
        WorkToolHands.Offer(a,craft);
        DailyHands.Attach(a,frameA,1);
        Check("committed daily attachment replaces its matching draw",frameA.Attached.SequenceEqual(new[]{craft})&&!NativeRan(a,craft));
    });

    a.jobs.curDriver=new JobDriver_Mine();
    WorkToolHands.Draw(a,()=>{
        WorkToolHands.Offer(a,mine);
        WorkToolHands.Attach(frameA,.4f);
        Check("new work offer can draw natively during its approach",frameA.Attached.Count==1&&NativeRan(a,mine));
    });
    WorkToolHands.Draw(a,()=>{
        WorkToolHands.Offer(a,mine);
        WorkToolHands.Attach(frameA,1);
        Check("committed work attachment replaces its matching draw",frameA.Attached.SequenceEqual(new[]{craft,mine})&&!NativeRan(a,mine));
    });
    a.InScope=false;
    WorkToolHands.Draw(a,()=>{
        WorkToolHands.Offer(a,mine);
        Check("same-model host-only pass draws its native tool",NativeRan(a,mine));
    });
    a.InScope=true;

    WorkToolHands.Draw(b,()=>{
        WorkToolHands.Offer(b,craft);DailyHands.Attach(b,frameB,1);
        WorkToolHands.Draw(a,()=>WorkToolHands.Offer(a,mine));
        Check("another actor keeps its own committed ticket",!NativeRan(b,craft));
    });
    WorkToolHands.Draw(b,()=>{
        WorkToolHands.Offer(b,null);
        DailyHands.Attach(b,frameB,1);
        Check("withdrawn daily offer cannot attach the previous model",frameB.Attached.SequenceEqual(new[]{craft}));
        Check("withdrawn daily offer clears the native suppression",NativeRan(b,craft));
    });
    WorkToolHands.Draw(b,()=>{
        WorkToolHands.Offer(b,mine);DailyHands.Attach(b,frameB,1);
        Check("new daily offer can attach the replacement model",frameB.Attached.Last()==mine&&!NativeRan(b,mine));
    });
    Time.frameCount++;
    WorkToolHands.Draw(b,()=>{
        WorkToolHands.Offer(b,null);
        Check("next-frame pass retains native fallback",NativeRan(b,mine)&&Find.TickManager.TicksGame==720);
    });

    return failures==0?0:1;
}

// A provider may replace its visual model while the same pawn works the same target.
var providerPawn=new Pawn();
providerPawn.jobs.curDriver=new JobDriver_CleanFilth();
var providerFrame=new FigureFrame(providerPawn);
WorkToolHands.Draw(providerPawn,()=>{
    WorkToolHands.Offer(providerPawn,craft);WorkToolHands.Attach(providerFrame,1);
    var firstFit=new HandPlacement.Result();
    WorkToolHands.MarkShaftFitted(providerPawn,firstFit);
    int originalStart=WorkToolHands.StrokeStart(providerPawn);
    Find.TickManager.TicksGame+=4;Time.frameCount++;
    WorkToolHands.Offer(providerPawn,craft);
    Check("unchanged source retains the solved shaft and stroke",
          ReferenceEquals(WorkToolHands.CurrentFit(providerPawn),firstFit)&&WorkToolHands.StrokeStart(providerPawn)==originalStart);
    var newSource=new Model(craft.Name); // Same label and driver, distinct model.
    WorkToolHands.Offer(providerPawn,newSource);
    WorkToolHands.Attach(providerFrame,.5f);
    Check("model change during approach still draws the offered native model",
          providerFrame.Attached.Count==1&&NativeRan(providerPawn,newSource));
    WorkToolHands.Attach(providerFrame,1);
    Check("committed attachment uses the newly offered model instance",
          ReferenceEquals(providerFrame.Attached.Last(),newSource)&&!NativeRan(providerPawn,newSource));
    Check("new source invalidates shaft geometry solved for its predecessor",WorkToolHands.CurrentFit(providerPawn)==null);
    Check("changing only the model preserves the running stroke",WorkToolHands.StrokeStart(providerPawn)==originalStart);
});
return failures==0?0:1;
