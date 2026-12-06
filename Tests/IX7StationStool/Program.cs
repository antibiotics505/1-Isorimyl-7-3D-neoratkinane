namespace Fixture;

static class Program {
    record struct Draw(Vector3 Position,float Height,int Stools);
    static readonly Vector3 Start=new(.5f,0,.5f);
    static readonly Vector3 Next=new(.8f,0,.3f);
    static int submissions,failed;

    // The standing renderer takes the lift before raising the figure hook. Use
    // its returned transform in the production hand draw, including stool submission.
    static Draw Render(Pawn p,Vector3 location) {
        submissions=0;
        Time.frameCount++;
        BodyPartMotion.Clock=Find.TickManager.TicksGame;
        float height=DailyHands.StationLift(p,ref location);
        HandPoses.Draw(new FigureFrame{Pawn=p},Matrix4x4.Translate(location+Vector3.up*height),new MaterialPropertyBlock());
        return new(location,height,submissions);
    }

    static (Pawn,Draw) Working() {
        Find.TickManager.Paused=false;
        Find.TickManager.TicksGame=700;
        var station=new Building{Spawned=true,def=new Def{defName="FixtureBench"},Rect=new CellRect{minX=1,maxX=1,minZ=0,maxZ=0,Contents=[new IntVec3(1,0)]}};
        var pawn=new Pawn{Spawned=true,DrawPos=Start,Map=new Dictionary<IntVec3,List<Thing>>{[new(1,0)]=[station]}};
        pawn.CurJob=new Job{def=new Def{defName="DoBill"},targetA=new Target{Thing=station},RecipeDef=new Recipe{workSkill=SkillDefOf.Cooking}};
        pawn.jobs.curDriver=new JobDriver{Current=new Toil{debugName="DoRecipeWork",defaultCompleteMode=ToilCompleteMode.Delay}};
        Draw frame=default;
        for(int i=0;i<55;i++){
            Find.TickManager.TicksGame++;
            frame=Render(pawn,Start);
        }
        if(frame.Stools!=1||frame.Height<=Carried.Height+.15f||(frame.Position-Start-Carried.Offset).magnitude<=.1f)
            throw new Exception($"Cook never stood on the stool (submissions {frame.Stools}, lift {frame.Height})");
        return (pawn,frame);
    }

    static bool Native(Draw draw,Vector3 location)=>draw.Stools==0&&Math.Abs(draw.Height-Carried.Height)<.0001f
        &&(draw.Position-location-Carried.Offset).magnitude<.0001f;
    static void Check(string name,bool pass){
        Console.WriteLine((pass?"PASS ":"FAIL ")+name);
        if(!pass)failed++;
    }
    static void Cancel(Pawn p){
        p.CurJob=null;
        p.jobs.curDriver=null;
    }

    public static int Main(){
        Forms.Height=_=>1.45f;
        DynamicModels.Submit=(_,_,_,_)=>submissions++;
        var (pawn,working)=Working();
        Find.TickManager.Paused=true;
        var paused=Render(pawn,Next);
        Check("paused recipe holds its placed stool and figure position through native jostling",
            paused.Stools==1&&Math.Abs(paused.Height-working.Height)<.0001f&&(paused.Position-working.Position).magnitude<.0001f);
        pawn.Drafted=true;
        Cancel(pawn);
        var release=Render(pawn,Next);
        Console.WriteLine($"draft frame: stool={release.Stools} height={release.Height:F3} native={Carried.Height:F3} x={release.Position.x:F3} nativeX={Next.x+Carried.Offset.x:F3}");
        Check("paused draft uses the native position and lift on the first stool-free pass",Native(release,Next));
        Check("paused redraw after draft follows the latest native draw position",Native(Render(pawn,Start),Start));

        (pawn,working)=Working();
        Find.TickManager.Paused=true;
        pawn.CurJob=new Job{def=new Def{defName="Wait"}};
        pawn.jobs.curDriver=new JobDriver{Current=new Toil{debugName="Wait",defaultCompleteMode=ToilCompleteMode.Delay}};
        Check("new driver on the frozen tick inherits no workstation displacement",Native(Render(pawn,Next),Next));

        (pawn,working)=Working();
        Cancel(pawn);
        Find.TickManager.TicksGame++;
        var stepping=Render(pawn,Start);
        Check("unpaused departure retains the existing step-down",stepping.Stools==0&&stepping.Height<working.Height&&stepping.Height>Carried.Height);
        Find.TickManager.Paused=true;
        var midway=Render(pawn,Start);
        Check("pausing an ongoing step-down holds the last world-tick sample",midway.Stools==0
            &&Math.Abs(midway.Height-stepping.Height)<.0001f&&(midway.Position-stepping.Position).magnitude<.0001f);
        Find.TickManager.Paused=false;
        for(int i=0;i<40;i++){Find.TickManager.TicksGame++;stepping=Render(pawn,Start);}
        Check("unpaused step-down finishes at the native transform",Native(stepping,Start));

        var first=new Pawn{Spawned=true};
        Cancel(first);Find.TickManager.Paused=true;
        Check("first figure for an idle pawn starts at its native transform",Native(Render(first,Next),Next));
        return failed==0?0:1;
    }
}
