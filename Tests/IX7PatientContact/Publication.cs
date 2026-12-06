namespace Fixture;

static partial class Program {
    static int Publication(){
        foreach(bool meal in new[]{false,true}){
            string action=meal?"feeding":"tending";
            var old=Bed(-3);var current=Bed(0);var origin=new Vector3(0,0,.05f);
            var p=Patient(old,0);DrawPatient(p);SetBed(p,current,0);
            var native=Care(Patient(current,0),meal,origin);
            bool AtNative()=>Same(Care(p,meal,origin),native);
            bool Draw(Action beforeRemember=null,Action beforeColor=null){
                var prior=p.story.BeforeColor;p.story.BeforeColor=beforeColor;
                try{return PlaybackMod.DrawInBed(new FigureFrame{Pawn=p,Lying=true,BeforeRemember=beforeRemember});}
                finally{p.story.BeforeColor=prior;}
            }

            BedRest.NativeDraw(p,()=>Check(action+" interrupted provider has not taken over",!Draw(
                beforeRemember:()=>throw new FixtureDrawError())));
            Check(action+" interrupted after preparing new bed uses native contact",AtNative());

            BedRest.NativeDraw(p,()=>Check(action+" recorded root alone has not taken over",!Draw(
                beforeColor:()=>throw new FixtureDrawError())));
            Check(action+" recorded root without takeover uses native contact",AtNative());

            // The same matrix is already present from the interrupted attempt.
            // A new pass that fails earlier must not borrow that publication.
            BedRest.NativeDraw(p,()=>Draw(beforeRemember:()=>throw new FixtureDrawError()));
            Check(action+" rejects an identical root left by a previous pass",AtNative());

            BedRest.NativeDraw(p,()=>{
                Check(action+" successful provider claims the body",Draw());
                Check(action+" successful transfer takes over contact",!AtNative());
                BedRest.NativeDraw(p,()=>{
                    Draw(beforeRemember:()=>throw new FixtureDrawError());
                    Check(action+" nested interrupted pass uses native contact inside",AtNative());
                });
                Check(action+" nested interrupted pass restores outer contact",!AtNative());
                var outerContact=Care(p,meal,origin);
                SetBed(p,old,0);
                BedRest.NativeDraw(p,()=>Draw());
                SetBed(p,current,0);
                Check(action+" a nested successful draw preserves the outer root",Same(outerContact,Care(p,meal,origin)));
            });
            Time.frameCount+=3;
            Check(action+" keeps successful takeover across frames",!AtNative());

            BedRest.NativeDraw(p,null);
            Check(action+" skipped provider withdraws contact",AtNative());

            Current.Game=null;
            BedRest.NativeDraw(p,()=>Draw());
            Check(action+" body record unavailable during teardown uses native contact",AtNative());
            Current.Game=new Game();
            BedRest.NativeDraw(p,()=>Draw());
            new BodyProfileLifecycle53(Current.Game).LoadedGame();
            Check(action+" load invalidation withdraws previous publication",AtNative());
            BedRest.NativeDraw(p,()=>Draw());
            Check(action+" first publication after loading restores contact",!AtNative());
        }
        return failed==0?0:1;
    }
}
