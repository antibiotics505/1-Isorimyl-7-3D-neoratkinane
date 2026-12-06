namespace Fixture;

static class DrawCases {
    public static void Run(Action<string,bool> check) {
        void Scenario(string name,DailyHands.Act action,int id,Func<FigureFrame,bool> scenario) {
            var pawn=new Pawn{Spawned=true,thingIDNumber=id};
            pawn.carryTracker.CarriedThing=action==DailyHands.Act.Rescue?new Pawn():new Thing();
            var frame=new FigureFrame{Pawn=pawn};
            DailyHands.Selected=action;
            Graphics.ThrowOnMesh=-1;Graphics.WhileDrawing=null;
            UnsupportedParts.Missing=0;
            PlaybackMod.Ready=true;PlaybackMod.ShowCharacterOutline=false;
            Time.frameCount=210;BodyPartMotion.Clock=Find.TickManager.TicksGame=907;
            Find.TickManager.Paused=true;
            check(name,scenario(frame));
        }
        void Draw(FigureFrame frame) {
            Graphics.SkinMask=0;
            PlaybackMod.Draw(frame);
        }
        bool Owns(FigureFrame frame) {
            Vector3 hold=default;
            return DailyHands.HeldAnchor(frame.Pawn,ref hold);
        }
        Scenario("visible then body-hidden pass withdraws the same-frame hold",DailyHands.Act.Read,3,frame=>{
            Draw(frame);bool appeared=Graphics.SkinMask==3&&Owns(frame);
            frame.BodyShown=false;Draw(frame);
            return appeared&&Graphics.SkinMask==0&&!Owns(frame);
        });
        Scenario("figure early return withdraws the same-frame hold",DailyHands.Act.Read,3,frame=>{
            Draw(frame);bool appeared=Graphics.SkinMask==3&&Owns(frame);
            PlaybackMod.Ready=false;Draw(frame);
            return appeared&&Graphics.SkinMask==0&&!Owns(frame);
        });
        foreach(int support in new[]{1,2}) {
            int id=Enumerable.Range(0,100).First(i=>(DailyHands.StyleFor(new Pawn{thingIDNumber=i},DailyHands.Act.Offer)==1?2:1)==support);
            foreach(bool missingSupport in new[]{true,false}) {
                int missing=missingSupport?support:3^support;
                string side=support==1?"left":"right";
                Scenario($"one-side prop ({side} support), {(missingSupport?"absent support withdraws":"absent other side preserves")} hold",DailyHands.Act.Offer,id,frame=>{
                    Draw(frame);bool appeared=Graphics.SkinMask==3&&Owns(frame);
                    UnsupportedParts.Missing=missing;Draw(frame);
                    return appeared&&Graphics.SkinMask==(3^missing)&&Owns(frame)==!missingSupport;
                });
            }
        }
        foreach(var action in new[]{DailyHands.Act.Read,DailyHands.Act.Rescue}) {
            foreach(int missing in new[]{1,2}) {
                Scenario($"{action} withdraws hold when skin {(missing==1?"left":"right")} is missing",action,3,frame=>{
                    Draw(frame);bool appeared=Graphics.SkinMask==3&&Owns(frame);
                    UnsupportedParts.Missing=missing;Draw(frame);
                    return appeared&&Graphics.SkinMask==(3^missing)&&!Owns(frame);
                });
            }
        }
        Scenario("partial mesh submission failure withdraws hold until a full retry",DailyHands.Act.Read,3,frame=>{
            Draw(frame);bool appeared=Owns(frame);
            bool leakedDuringSubmission=false;
            Graphics.WhileDrawing=()=>leakedDuringSubmission|=Owns(frame);
            Graphics.ThrowOnMesh=2;
            try {Draw(frame);return false;} catch(DrawFailure) {}
            bool withdrawn=Graphics.SkinMask==1&&!Owns(frame);
            Graphics.ThrowOnMesh=-1;
            Draw(frame);
            return appeared&&withdrawn&&!leakedDuringSubmission&&Graphics.SkinMask==3&&Owns(frame);
        });
    }
}
