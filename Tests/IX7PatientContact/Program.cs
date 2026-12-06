namespace Fixture;

static partial class Program {
    static int nextID=10,failed;
    static readonly object Map=new();
    static bool Same((Vector3 L,Vector3 R) a,(Vector3 L,Vector3 R) b) =>
        (a.L-b.L).magnitude+(a.R-b.R).magnitude<.00001f;
    static void Check(string name,bool pass){Console.WriteLine((pass?"PASS ":"FAIL ")+name);if(!pass)failed++;}
    static Building_Bed Bed(int x)=>new(){Spawned=true,Position=new(x,0)};
    static Pawn Patient(Building_Bed bed,int slot) {
        var p=new Pawn{thingIDNumber=nextID++,Spawned=true,Map=Map};
        SetBed(p,bed,slot);
        return p;
    }
    static void SetBed(Pawn p,Building_Bed bed,int slot){
        p.Bed=bed;p.Slot=slot;p.Position=bed.GetSleepingSlotPos(slot);p.DrawPos=p.Position.ToVector3Shifted();
    }
    static void DrawPatient(Pawn p){
        Time.frameCount++;
        PlaybackMod.DrawInBed(new FigureFrame{Pawn=p,Lying=true});
    }
    // Start the native job off-camera while the patient is already in the new
    // bed. The first visible doctor pass can precede the patient's redraw.
    static Pawn Doctor(Pawn patient,bool meal,Vector3 origin){
        var doctor=new Pawn{Spawned=true,Map=patient.Map,DrawPos=origin};
        var action=meal?DailyHands.Act.Feed:DailyHands.Act.Tend;
        int style=DailyHands.StyleFor(new Pawn{thingIDNumber=111},action);
        do{doctor.thingIDNumber=nextID++;}while(DailyHands.StyleFor(doctor,action)!=style);
        doctor.CurJob=new Job{def=new Def{defName=meal?"FeedPatient":"TendPatient"}};
        if(meal){
            doctor.CurJob.targetB.Thing=patient;
            doctor.carryTracker.CarriedThing=new Thing{def=new Def{IsIngestible=true}};
        }else doctor.CurJob.targetA.Thing=patient;
        doctor.jobs.curDriver.Current=new Toil{debugName=meal?"ChewIngestible":"Wait",
            handlingFacing=true,tickIntervalAction=()=>{},defaultCompleteMode=ToilCompleteMode.Delay};
        return doctor;
    }
    static (Vector3 L,Vector3 R) CareFrame(Pawn doctor,int tick){
        var f=new FigureFrame{Pawn=doctor};
        (Vector3 L,Vector3 R) points=default;
        Graphics.OnSubmit=(mesh,at)=>{if(mesh==0)points.L=at;if(mesh==2)points.R=at;};
        Time.frameCount++;BodyPartMotion.Clock=Find.TickManager.TicksGame=tick;
        HandPoses.Draw(f,Matrix4x4.Translate(doctor.DrawPos),new MaterialPropertyBlock());
        if(points.L.sqrMagnitude==0||points.R.sqrMagnitude==0)throw new Exception("No two submitted hand meshes");
        return points;
    }
    static (Vector3 L,Vector3 R) Care(Pawn patient,bool meal,Vector3 origin,int duration=24){
        var doctor=Doctor(patient,meal,origin);
        int start=Find.TickManager.TicksGame+1;
        CareFrame(doctor,start);
        if(duration!=1)CareFrame(doctor,start+12);
        return CareFrame(doctor,start+duration);
    }
    static int FirstDraw(){
        foreach(bool meal in new[]{false,true}){
            string action=meal?"feeding":"tending";
            var old=Bed(-3);var current=Bed(0);var origin=new Vector3(0,0,.05f);
            var patient=Patient(old,0);
            DrawPatient(patient);
            var doctor=Doctor(patient,meal,origin);
            var control=Doctor(patient,meal,origin);
            Find.TickManager.Paused=false;
            int start=Find.TickManager.TicksGame+1;
            foreach(int age in new[]{0,12,24}){
                var actual=CareFrame(doctor,start+age);
                var reference=CareFrame(control,start+age);
                if(!Same(actual,reference))throw new Exception("Caregivers did not reach the same pre-transfer pose");
            }
            // Both providers enter the transfer with the same established contact and phase.
            // The reference targets a new patient in B whose body has never been published.
            Find.TickManager.Paused=true;
            int tick=Find.TickManager.TicksGame;
            SetBed(patient,current,0);
            (meal?control.CurJob.targetB:control.CurJob.targetA).Thing=Patient(current,0);
            var first=CareFrame(doctor,tick);
            var native=CareFrame(control,tick);
            Console.WriteLine(FormattableString.Invariant(
                $"{action} first hand centres x={first.L.x:F4},{first.R.x:F4}; native B={native.L.x:F4},{native.R.x:F4}; tick={tick}"));
            Check(action+" first post-transfer hand submissions use native B",Same(first,native));
            Check(action+" a second paused pass preserves both centres",Same(first,CareFrame(doctor,tick)));
            DrawPatient(patient);
            var published=CareFrame(doctor,tick);
            Check(action+" the next pass follows the published patient at the frozen tick",!Same(published,native)&&Find.TickManager.TicksGame==tick);
        }
        return failed==0?0:1;
    }
    public static int Main(string[] args){
        Find.TickManager.TicksGame=500;
        Forms.Height=_=>.35f;
        if(args.Contains("--first-draw"))return FirstDraw();
        if(args.Contains("--publication"))return Publication();
        foreach(bool meal in new[]{false,true}){
            string action=meal?"feeding":"tending";
            var old=Bed(-3);var current=Bed(0);var origin=new Vector3(0,0,.05f);
            var moved=Patient(old,0);
            DrawPatient(moved);
            SetBed(moved,current,0);
            var fresh=Patient(current,0);
            var native=Care(fresh,meal,origin);
            var actual=Care(moved,meal,origin);
            Console.WriteLine($"{action} transfer hand x={actual.L.x:F4},{actual.R.x:F4}; first draw control={native.L.x:F4},{native.R.x:F4}");
            Check(action+" after transfer uses current bed before patient redraw",Same(actual,native));
            Check(action+" uses current bed on first advancing care sample",
                Same(Care(moved,meal,origin,1),Care(fresh,meal,origin,1)));
            DrawPatient(moved);
            var posed=Care(moved,meal,origin);
            Check(action+" uses the newly posed patient on the next doctor pass",!Same(posed,native));
            Time.frameCount+=3;
            Check(action+" keeps the matched pose across later render frames",Same(posed,Care(moved,meal,origin)));

            moved.DrawEligible=false;
            Check(action+" withdraws the old pose when the patient stops using the figure",Same(Care(moved,meal,origin),native));
            moved.DrawEligible=true;
            current.SleepingSlotsCount=1;moved.Slot=null;
            Check(action+" retains the implicit only slot on a single bed",Same(Care(moved,meal,origin),posed));

            var paired=Bed(0);origin=new Vector3(1,0,0);
            moved=Patient(paired,0);DrawPatient(moved);
            moved.Slot=null;
            fresh=Patient(paired,0);fresh.Slot=null;
            Check(action+" leaves an unassigned multi-slot patient at native geometry",
                Same(Care(moved,meal,origin),Care(fresh,meal,origin)));
            SetBed(moved,paired,1);
            native=Care(Patient(paired,1),meal,origin);
            Check(action+" rejects the other sleeping slot of the same bed",
                Same(Care(moved,meal,origin),native));
        }
        return failed==0?0:1;
    }
}
