using RatkinFacePlaybackTest;

int failures=0;
void Check(string name,bool pass){
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failures++;
}
var frame=new FigureFrame();
var pawn=frame.Pawn;
var fit=new HandPlacement.Result();
Vector3 left=default,right=default,anchor=default;
bool Apply()=>CarryWearHands.Apply(frame,fit,Matrix4x4.identity,ref left,ref right,false);
bool Anchor()=>CarryWearHands.CarriedAnchor(pawn,ref anchor);
foreach(string missing in new[]{"graphic","material","solid"}){
    var item=new Thing();
    pawn.carryTracker.CarriedThing=item;
    if(missing!="graphic")item.Graphic=new();
    var delayed=new SpriteSolids.Deferred();
    if(missing=="solid")item.Graphic.Material=delayed;
    Check(missing+" absent leaves the native carry in control",!Apply()&&!Anchor());
    item.Graphic??=new();
    if(missing=="solid")delayed.Surface=new SpriteSolids.Solid();
    else item.Graphic.Material=new SpriteSolids.Solid();
    Check(missing+" arrives during the paused carry and supplies both hands",Apply()&&left.x<right.x);
    Check(missing+" recovery publishes the live cargo anchor",Anchor()&&anchor.z>0);
    int calls=SpriteSolids.Reads;
    Check(missing+" repeat uses the established contacts",Apply()&&Anchor()&&SpriteSolids.Reads==calls);
    Time.frameCount++;
    Check(missing+" recovered cargo stays attached on the next draw",Apply()&&Anchor());
    pawn.carryTracker.CarriedThing=null;
    Check(missing+" dropping releases the anchor immediately",!Anchor()&&!Apply());
}
var ready=new Thing{Graphic=new Graphic{Material=new SpriteSolids.Solid()}};
pawn.carryTracker.CarriedThing=ready;
Check("ready ordinary cargo still attaches on its first draw",Apply()&&Anchor());
return failures==0?0:1;
