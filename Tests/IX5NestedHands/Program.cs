using Fixture;

var outer=new FigureFrame{Pawn=new Pawn{Spawned=true}};
var inner=new FigureFrame{Pawn=new Pawn{Spawned=true}};
var prop=new Thing();
var innerLeft=new EquipmentGrip(new(-.62f,.31f,.11f),default);
var innerRight=new EquipmentGrip(new(.68f,.47f,.3f),default);
var outerRight=new EquipmentGrip(new(.57f,.32f,.12f),default);
var submitted=new List<(int Mesh,Vector3 Point)>();
Graphics.OnSubmit=(mesh,point)=>submitted.Add((mesh,point));
int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
bool Near(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<.000001f;
Time.frameCount=177;Find.TickManager.TicksGame=700;Find.TickManager.Paused=true;
PlaybackMod.DailyActive=false;

foreach(bool hold in new[]{false,true}){
    bool reenter=false;
    EquipmentHands.Resolve=(figure,body)=>{
        if(figure==inner)return new(prop,innerLeft,innerRight);
        if(reenter)PlaybackMod.Draw(inner);
        return hold?new(prop,null,outerRight):default;
    };
    submitted.Clear();
    PlaybackMod.Draw(outer);
    var control=submitted.ToArray();
    reenter=true;
    submitted.Clear();
    PlaybackMod.Draw(outer);
    string label=hold?"one-hand grip":"free hands";
    Check(label+" outer-only submits its own skin centres",control.Length==2&&control[0].Mesh==0&&control[1].Mesh==2&&
        Near(control[0].Point,new(-.4f,.2f,0))&&Near(control[1].Point,hold?outerRight.Position:new(.4f,.2f,0)));
    Check(label+" nested draw submits both inner centres",submitted.Count==4&&
        Near(submitted[0].Point,innerLeft.Position)&&Near(submitted[1].Point,innerRight.Position));
    Check(label+" outer left mesh resumes its sampled centre",submitted.Count==4&&Near(submitted[2].Point,control[0].Point));
    Check(label+" outer right mesh resumes its sampled centre",submitted.Count==4&&Near(submitted[3].Point,control[1].Point));
}
// Providers also read the in-flight public review fields. Use different poses
// and centres for the preceding actor, the current actor and the nested draw.
HandPoses.OverridePose=2;
EquipmentHands.Resolve=(f,b)=>new(prop,innerLeft,innerRight);
PlaybackMod.Draw(inner);
bool currentSeen=false,restored=false;
EquipmentHands.Resolve=(figure,body)=>{
    if(figure==inner)return new(prop,innerLeft,innerRight);
    bool OuterSample()=>HandPoses.LastPose==0&&Near(HandPoses.LastLeft,new(-.4f,.2f,0))&&Near(HandPoses.LastRight,new(.4f,.2f,0));
    currentSeen=OuterSample();
    HandPoses.OverridePose=2;Graphics.ThrowOnMesh=2;
    try{PlaybackMod.Draw(inner);}catch(DrawFailure){}
    finally{Graphics.ThrowOnMesh=-1;HandPoses.OverridePose=0;}
    restored=OuterSample();
    return default;
};
HandPoses.OverridePose=0;
PlaybackMod.Draw(outer);
Check("resolver sees current presampled hands after a differently posed pawn",currentSeen);
Check("resolver sees outer pose and centres again after nested fault",restored);

// Exercise the production DailyHands.Apply transition selector with the
// immediately preceding pawn in a different pose. At 1/11 weight a hand
// starting at the side has moved outwards, before any forward travel.
var reader=new FigureFrame{Pawn=new Pawn{Spawned=true}};
reader.Pawn.carryTracker.CarriedThing=new Thing();
PlaybackMod.DailyActive=true;
DailyHands.Selected=DailyHands.Act.Read;
Clothing59.Fit.TransitLeftX=-.7f;Clothing59.Fit.TransitRightX=.7f;
EquipmentHands.Resolve=(f,b)=>default;
BodyPartMotion.Clock=700;
PlaybackMod.Draw(reader);
DailyHands.Selected=DailyHands.Act.None;HandPoses.OverridePose=2;
PlaybackMod.Draw(inner);
DailyHands.Selected=DailyHands.Act.Read;HandPoses.OverridePose=0;
BodyPartMotion.Clock=701;Find.TickManager.TicksGame=701;Find.TickManager.Paused=false;
submitted.Clear();PlaybackMod.Draw(reader);
Check("reader uses current side pose for partial daily transition",submitted.Count==2&&
    submitted[0].Point.x<-.4f&&submitted[1].Point.x>.4f&&submitted.All(s=>Math.Abs(s.Point.z)<.000001f));
PlaybackMod.DailyActive=false;HandPoses.OverridePose=2;
PlaybackMod.Draw(inner);
CarryWearHands.PartialCarry=outer.Pawn;HandPoses.OverridePose=0;
submitted.Clear();PlaybackMod.Draw(outer);
Check("carrier uses current side pose for partial carry transition",submitted.Count==2&&
    submitted[0].Point.x<-.4f&&submitted[1].Point.x>.4f&&submitted.All(s=>Math.Abs(s.Point.z)<.000001f));
return failures==0?0:1;

namespace Fixture {
    static partial class PlaybackMod { public static bool GripActive=true; }
    static partial class WeaponEquipment59 {
        public static (float Left,float Right) GripWeights(Pawn pawn)=>(1,1);
        public static void CombatFreeHands(FigureFrame frame,Vector3 originalLeft,Vector3 originalRight,
            ref Vector3 left,ref Vector3 right,bool leftHeld,bool rightHeld){}
    }
}
