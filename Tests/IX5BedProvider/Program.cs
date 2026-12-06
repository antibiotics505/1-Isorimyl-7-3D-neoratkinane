using IsoRim;
int failed=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;}
var f=new FigureFrame();
var pawn=f.Pawn;
var bed=pawn.Bed;
var native=new Vector3(80,5,20);
var root=Matrix4x4.identity;
Vector3 Blanket()=>SleeperBlanket.Origin(pawn,bed,native);
BedRest.HookBlanket();
PlaybackMod.Register(pawn.def);
Find.TickManager.TicksGame=100;
People.Pass(f);
Time.frameCount++;
Find.TickManager.TicksGame=100+380+(int)((747796405u>>16)%360)+45;
People.Pass(f);
var owned=Blanket();
var head=BedRest.Head(pawn,root);
Check("owned sleeper publishes a blanket edge and a sleeping head", owned!=native&&head!=root);
foreach(bool overrideRace in new[]{true,false}){
    string name=overrideRace?"native race policy":"provider unready";
    if(overrideRace)PawnFigureOwnership.DefaultPolicy=false;
    else pawn.story=null;
    int before=PlaybackMod.Draws;
    People.Pass(f,afterHook:()=>{
        Check(name+" skips the registered callback",PlaybackMod.Draws==before);
        Check(name+" uses native blanket coordinates",Blanket()==native);
        Check(name+" releases body and head geometry",!BedRest.BodyUnderCover(f)&&BedRest.FigureRoot(f,root)==root&&BedRest.Head(pawn,root)==root);
    });
    PawnFigureOwnership.DefaultPolicy=true;pawn.story=new();
    Check(name+" restores eligibility without reviving an old placement",Blanket()==native);
    People.Pass(f);
    Check(name+" fresh draw recovers the same paused placement",Blanket()==owned&&BedRest.Head(pawn,root)==head);
}
People.Pass(f,afterHook:()=>{
    PawnFigureOwnership.DefaultPolicy=false;
    People.Pass(f,afterHook:()=>Check("nested skipped pass uses the native blanket",Blanket()==native));
    PawnFigureOwnership.DefaultPolicy=true;
    Check("returning to the outer sleeper restores its own blanket",Blanket()==owned);
    pawn.Slot=1;
    People.Pass(f,afterHook:()=>Check("nested owned pass publishes its own sleeping slot",Blanket()!=native&&Blanket()!=owned));
    pawn.Slot=0;
    Check("nested owned slot leaves outer placement intact",Blanket()==owned);
});
pawn.Slot=1;
Check("same bed reassignment before the cover preserves native coordinates",Blanket()==native);
People.Pass(f);
Check("a newly placed second slot publishes its own cover",Blanket()!=native&&Blanket()!=owned);
pawn.Slot=null;
Check("unassigned double bed before the cover preserves native coordinates",Blanket()==native);
pawn.Slot=0;bed.SleepingSlotsCount=1;People.Pass(f);pawn.Slot=null;
Check("a single implicit sleeping slot keeps its valid cover",Blanket()==owned);
var visitor=new FigureFrame();
People.Pass(visitor,afterHook:()=>Check("unregistered race keeps native geometry",SleeperBlanket.Origin(visitor.Pawn,visitor.Pawn.Bed,native)==native));
Check("a different pawn does not disturb the paused sleeper",Blanket()==owned);
return failed==0?0:1;
