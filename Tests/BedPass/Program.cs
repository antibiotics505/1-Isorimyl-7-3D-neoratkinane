int failures=0;
void Check(string name,bool ok) {
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
var root=Matrix4x4.identity;
var origin=new Vector3(500,0,400);
var f=new FigureFrame();
var bed=f.Pawn.Bed;
Find.TickManager.TicksGame=100;
PlaybackMod.Draw(f);
Find.TickManager.TicksGame=100+380+(int)((747796405u>>16)%360)+45;
Time.frameCount++;
PlaybackMod.Draw(f);
var validRoot=BedRest.FigureRoot(f,root);
var validHead=BedRest.Head(f.Pawn,root);
Check("valid sleeping pose places body and turns head",validRoot!=root&&validHead!=root&&BedRest.BodyUnderCover(f));
Check("valid blanket uses the current sleeper edge",BedRest.Blanket(f,bed,origin)!=origin);
foreach(var state in new[]{"carried","ground","unassigned","ineligible"}) {
    if(state=="carried")f.Carried=true;
    if(state=="ground")f.Pawn.Bed=null;
    if(state=="unassigned")f.Pawn.Slot=null;
    if(state=="ineligible")PlaybackMod.Enabled=false;
    PlaybackMod.Draw(f);
    Check(state+" pass releases bed placement and cover",BedRest.FigureRoot(f,root)==root&&!BedRest.BodyUnderCover(f)&&BedRest.Blanket(f,bed,origin)==origin);
    Check(state+" pass releases sleeping head tilt",BedRest.Head(f.Pawn,root)==root);
    Vector3 old=BedRest.LastMeasured(f.Pawn);
    BedRest.MeasureHead(f.Pawn,origin,root,root);
    Check(state+" pass ignores unrelated head measurements",BedRest.LastMeasured(f.Pawn)==old);
    f.Carried=false;f.Pawn.Bed=bed;f.Pawn.Slot=0;PlaybackMod.Enabled=true;
    PlaybackMod.Draw(f);
    Check(state+" return preserves paused roll and reacquires the bed",BedRest.FigureRoot(f,root)==validRoot&&BedRest.Head(f.Pawn,root)==validHead&&BedRest.BodyUnderCover(f));
}
return failures==0?0:1;
