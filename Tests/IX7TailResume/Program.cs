int failures = 0;
void Check(string name,bool ok) {
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
    if (!ok) failures++;
}
bool Near(Vector3 a,Vector3 b) => (a-b).magnitude < 1e-5f;
Vector3 Draw(FigureFrame f) {
    ElasticMotion52.Submitted = null;
    TailRuntime.Draw(f,new(true),null,new(),new(),false);
    return ElasticMotion52.Submitted.vertices[2];
}
FigureFrame Moving(int id,int first) {
    Find.TickManager.Paused=false;
    var f=new FigureFrame { Pawn=new Pawn { thingIDNumber=id } };
    f.Pawn.pather.Moving=true;
    for(int i=0;i<=36;i++) {
        Find.TickManager.TicksGame=first+i;
        Time.frameCount++;
        Time.realtimeSinceStartupAsDouble+=1d/60;
        f.Pawn.DrawPos=new(i*.07f,0,0);
        f.Yaw=i*2;
        Draw(f);
    }
    return f;
}

TailRuntime.LoadTestMesh();
var f=Moving(4,100);
var sprint=Draw(f);
Check("a moving turning pawn bends the submitted mesh", !Near(sprint,Vector3.forward));
Find.TickManager.Paused=true;
Time.realtimeSinceStartupAsDouble+=2;
Check("an ordinary paused redraw retains the live tail", Near(Draw(f),sprint));
f.Pawn.pather.Moving=false;
Find.TickManager.Paused=false;
Find.TickManager.TicksGame+=4;
Time.frameCount++;
var settling=Draw(f);
Check("a continuously observed stop still settles through a bent pose", !Near(settling,Vector3.forward));

// The figure may be off-screen or suppressed while the game keeps ticking.
// Keep its existing mesh alive and return to a now stationary pawn while paused.
var oldMesh=ElasticMotion52.Submitted;
Find.TickManager.TicksGame+=45;
ElasticMotion52.Submitted=null;
TailRuntime.Draw(f,new(false),null,new(),new(),false);
Check("a suppressed figure submits no tail while the game advances",ElasticMotion52.Submitted==null);
Find.TickManager.TicksGame+=45;
Time.frameCount+=30;
Find.TickManager.Paused=true;
int uploads=TailRuntime.MeshUpdates;
var returned=Draw(f);
Console.WriteLine($"last visible tip {settling.V} first return {returned.V} uploads {TailRuntime.MeshUpdates-uploads}");
Check("stationary return starts with the same mesh pose as a fresh neutral tail", Near(returned,Vector3.forward));
Check("the existing mesh is updated on the first visible return", ReferenceEquals(oldMesh,ElasticMotion52.Submitted) && TailRuntime.MeshUpdates==uploads+1);
int afterReturn=TailRuntime.MeshUpdates;
Time.realtimeSinceStartupAsDouble+=6;
Check("paused redraw of the resumed pawn holds the new neutral mesh", Near(Draw(f),Vector3.forward));
Check("repeated paused draws leave the upload count unchanged",TailRuntime.MeshUpdates==afterReturn);

var transferred=Moving(8,300);
var oldTip=Draw(transferred);
Check("transfer control has a visibly displaced tip", !Near(oldTip,Vector3.forward));
transferred.Pawn.MapHeld=new Map();
transferred.Pawn.pather.Moving=false;
Find.TickManager.TicksGame++;
Time.frameCount++;
Find.TickManager.Paused=true;  // same distant-mesh upload slot as the departing draw
var arrival=Draw(transferred);
Check("first draw in the destination map reseeds even inside the old upload slot", Near(arrival,Vector3.forward));
var control=new FigureFrame { Pawn=new Pawn { thingIDNumber=12, MapHeld=transferred.Pawn.MapHeld } };
Check("arrival agrees with an independently drawn stationary pawn", Near(arrival,Draw(control)));
Find.TickManager.Paused=false;
for(int i=1;i<=8;i++) {
    Find.TickManager.TicksGame++;
    Time.frameCount++;
    arrival=Draw(transferred);
}
Check("spring velocities from the departure do not reappear after resume", Near(arrival,Draw(control)));
var disabled=Moving(16,500);
BodyPartMotion.Allowed=false;
Check("disabling the optional source still draws the neutral mesh",Near(Draw(disabled),Vector3.forward));
return failures==0 ? 0 : 1;
