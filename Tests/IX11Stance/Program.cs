return WeaponEquipment59.Replay();

static partial class WeaponEquipment59 {
    record struct Sample(float Deploy,float Attack,Vector3 Main,Quaternion Rotation,bool Visible);
    static Sample Draw(State state,FigureFrame frame,Vector3 contact,float yaw=0,bool mounted=false){
        ApplyStances(frame,state,true,contact,Quaternion.AngleAxis(yaw,Vector3.up),-1,mounted?Matrix4x4.identity:null);
        var part=state.Pose.Parts["body"];
        return new(state.Pose.DrawProgress,state.Pose.AttackProgress,part.BodyLocal.GetColumn(3),part.BodyLocal.rotation,part.Visible);
    }
    static void Start(int tick){
        Find.TickManager=new(){TicksGame=tick};Time.realtimeSinceStartupAsDouble=0;
        combat.MeleeEventTick=-1;combat.MeleeIndex=0;
    }
    static Sample[] Ready(int tick,bool mounted){
        Start(tick);var s=new State();var f=new FigureFrame();
        if(mounted)SeedMounted(s);
        var samples=new List<Sample>{Draw(s,f,default,mounted:mounted)};
        s.Pose.Held=true;
        for(int i=0;i<=8;i++){
            if(i>0)Find.TickManager.TicksGame++;
            samples.Add(Draw(s,f,new(.4f,.2f,0),mounted:mounted));
        }
        return samples.ToArray();
    }
    static Sample[] Aim(int tick){
        Start(tick);var s=new State();var f=new FigureFrame();
        s.Pose.Held=s.Pose.Aiming=true;s.Pose.ActiveVerb=new();
        f.Pawn.stances.curStance=new Stance_Warmup{startedTick=tick,ticksLeft=12};
        Draw(s,f,default);Find.TickManager.TicksGame++;
        var first=Draw(s,f,new(.4f,0,0),60);
        Find.TickManager.Paused=true;Time.realtimeSinceStartupAsDouble=60;
        var pause=Draw(s,f,new(.4f,0,0),60);
        Find.TickManager.Paused=false;Time.realtimeSinceStartupAsDouble=150;
        var resume=Draw(s,f,new(.4f,0,0),60);
        Time.realtimeSinceStartupAsDouble+=.5/60;
        return [first,pause,resume,Draw(s,f,new(.4f,0,0),60)];
    }
    static Sample[] Melee(int tick,bool detailed){
        Start(tick);CombatMotionEnabled=detailed;var s=new State();var f=new FigureFrame();
        s.Pose.Held=s.Pose.Aiming=true;s.Pose.ActiveVerb=new();s.Pose.ActiveVerb.verbProps.IsMeleeAttack=true;
        var stance=new Stance_Cooldown{startedTick=tick,ticksLeft=30};f.Pawn.stances.curStance=stance;
        var hits=new List<Sample>{Draw(s,f,new(.4f,.2f,0))};
        Find.TickManager.TicksGame++;stance.ticksLeft--;hits.Add(Draw(s,f,new(.4f,.2f,0)));
        Time.realtimeSinceStartupAsDouble+=.5/60;hits.Add(Draw(s,f,new(.4f,.2f,0)));
        CombatMotionEnabled=true;return hits.ToArray();
    }
    static bool Same(Sample a,Sample b){
        return a.Visible==b.Visible&&Math.Abs(a.Deploy-b.Deploy)<1e-6f&&Math.Abs(a.Attack-b.Attack)<1e-6f
            &&(a.Main-b.Main).sqrMagnitude<1e-10f&&Math.Abs(NDot(a.Rotation,b.Rotation))>.999999f;
    }
    static float NDot(Quaternion a,Quaternion b)=>System.Numerics.Quaternion.Dot(a.Q,b.Q);
    public static int Replay(){
        int failed=0;void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failed++;}
        var young=Ready(40,false);var mounted=Ready(40,true);var aim=Aim(40);var detailed=Melee(40,true);var basic=Melee(40,false);
        Check("ordinary ready pose first opens the main part on active tick one",young[1].Deploy==0&&Math.Abs(young[2].Deploy-1f/24)<1e-6&&young[2].Visible&&young[2].Main.x>0);
        Check("resolved mount waits for the authored hand reach",mounted.Take(7).All(v=>v.Deploy==0)&&mounted[7].Deploy>0);
        Check("aim follows on the first tick, holds through pause and resumes at a fractional tick",
            aim[0].Main.x>0&&aim[0].Main.x<.4f&&Math.Abs(NDot(aim[0].Rotation,Quaternion.identity))<.999f&&aim[0]==aim[1]&&aim[1]==aim[2]&&aim[3].Main.x>aim[2].Main.x);
        Check("native attack age and detailed sub-tick advance the placed main part",detailed[0].Attack==0&&detailed[1].Attack>0&&detailed[2].Attack>detailed[1].Attack&&detailed[1].Main!=detailed[0].Main);
        Check("basic mode follows integer cooldown age",basic[1].Attack>0&&basic[1]==basic[2]);
        foreach(int tick in new[]{(1<<24)-2,1<<24,(1<<25)+3}){
            void Compare(string name,Sample[] normal,Sample[] old){
                Check($"{name} keeps its relative timeline at tick {tick}",normal.Zip(old,Same).All(match=>match));
            }
            var oldAim=Aim(tick);var oldReady=Ready(tick,false);var oldDetailed=Melee(tick,true);
            Console.WriteLine($"tick {tick} first aim x {oldAim[0].Main.x:R}, deploy {oldReady[2].Deploy:R}, melee progress {oldDetailed[1].Attack:R}/{oldDetailed[2].Attack:R}");
            Compare("aim contact and rotation",aim,oldAim);Compare("visible draw",young,oldReady);
            Compare("mounted handoff",mounted,Ready(tick,true));Compare("detailed cooldown arc",detailed,oldDetailed);Compare("basic cooldown",basic,Melee(tick,false));
        }
        int late=(1<<24)+1;
        Start(late);
        var inventory=new State();var owner=new FigureFrame();_ = BodyPartMotion.Clock;
        Time.realtimeSinceStartupAsDouble=.25/60;SeedMounted(inventory);
        inventory.Pose.Held=inventory.Pose.Aiming=true;inventory.Pose.ActiveVerb=new();
        owner.Pawn.stances.curStance=new Stance_Warmup{startedTick=late,ticksLeft=20};
        var firstMounted=Draw(inventory,owner,new(.4f,.2f,0),mounted:true);
        Find.TickManager.TicksGame++;var nextMounted=Draw(inventory,owner,new(.4f,.2f,0),mounted:true);
        Check("inventory seed and first combat draw share the fractional tick",firstMounted.Deploy==0&&Math.Abs(nextMounted.Deploy-.75f/24)<1e-6);
        Start(late);var sway=new State();var readyOwner=new FigureFrame();sway.Pose.Held=true;
        sway.Asset.Motion.ReadySway=new(0,8,0);
        var prior=Draw(sway,readyOwner,default);
        Time.realtimeSinceStartupAsDouble=.5/60;var later=Draw(sway,readyOwner,default);
        float expectedY=8*(float)Math.Sin((late+.5)*.065f);
        var expectedRotation=Quaternion.AngleAxis(expectedY,Vector3.up);
        Check("ready sway follows the authored continuous angle between two late ticks",
            prior.Rotation!=later.Rotation&&Math.Abs(expectedRotation.Q.Y-later.Rotation.Q.Y)<1e-5f);
        return failed==0?0:1;
    }
}
