int failed=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;}
(float weight,bool attached,bool native)[] Work(int tick){
    var pawn=new Pawn();pawn.jobs.curDriver=new JobDriver_CleanFilth();
    var frame=new FigureFrame(pawn);var brush=new Model("offered work tool");
    var trace=new List<(float,bool,bool)>();
    Find.TickManager=new(){TicksGame=tick};Time.realtimeSinceStartupAsDouble=0;
    void Pass(bool working){
        frame.Attached.Clear();DynamicModels.Drawn.Clear();Time.frameCount++;
        WorkToolHands.Draw(pawn,()=>{
            WorkToolHands.Offer(pawn,working?brush:null);WorkToolHands.Advance(frame);WorkToolHands.Finish(pawn,brush);
            trace.Add((WorkToolHands.WeightForReview(pawn),frame.Attached.Contains(brush),DynamicModels.Drawn.Contains(brush)));
        });
    }
    Pass(true);
    for(int i=1;i<=10;i++){Find.TickManager.TicksGame++;Time.realtimeSinceStartupAsDouble=i/60d;Pass(true);}
    Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble+=30;Pass(false);
    Find.TickManager.Paused=false;Time.realtimeSinceStartupAsDouble+=10;Pass(false);
    Find.TickManager.TicksGame++;Pass(false);
    return trace.ToArray();
}
var young=Work(20);
Check("a working pawn begins approach on its first active tick",young[0].weight==0&&Math.Abs(young[1].weight-.1f)<1e-6f&&young[1].native);
Check("the tenth active tick first replaces the native work tool",young.Take(10).All(s=>!s.attached&&s.native)&&young[10]==(1f,true,false));
Check("paused cancellation preserves hand easing and immediately restores the native decision",young[11]==(1f,false,true)&&young[12]==young[11]);
Check("one resumed tick advances the authored sixteen-tick release",young[13]==(.9375f,false,true));
foreach(int tick in new[]{(1<<24)-2,1<<24,(1<<24)+3}){
    var old=Work(tick);
    Console.WriteLine($"tick {tick} weight at one {old[1].weight:R} at ten {old[10].weight:R} replacement {old[10].attached}");
    Check($"approach, native takeover and release retain their schedule at tick {tick}",young.SequenceEqual(old));
}
return failed==0?0:1;
