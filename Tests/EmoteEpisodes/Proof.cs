using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

class EpisodeTest {
    static int failures;
    class Actor {
        public readonly Pawn Pawn;
        public readonly FaceLive47.State Face=new();
        public Actor(int id) {Pawn=new(){thingIDNumber=id};Draw();}
        public void Draw(int? cue=null){if(cue.HasValue)Face.Cue=cue.Value;RatkinEmotes.Draw(Pawn,Face,Pawn.DrawPos,false);}
        public bool Owns=>EmoteBudget.Owns(Pawn.thingIDNumber);
    }
    static void Check(string name,Func<Actor,Actor,bool> scenario) {
        Time.frameCount=100;Find.TickManager.TicksGame=600;PlaybackMod.Preferences.MaxEmotes=1;
        EmoteBudget.Reset();
        bool pass=scenario(new Actor(1),new Actor(2));
        Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
        if(!pass)failures++;
    }
    static int Main(){
        int routine=1<<4, ordinary=1;
        foreach(bool advance in new[]{false,true}){
            Check(advance?"next tick admission":"same tick admission",(a,b)=>{
                a.Draw(routine);bool first=a.Owns&&!b.Owns;
                Time.frameCount++;if(advance)Find.TickManager.TicksGame++;
                a.Face.emote.vomited=true;a.Draw();b.Draw(ordinary);
                return first&&a.Owns&&!b.Owns&&a.Face.emote.reason==12;
            });
            Check(advance?"next tick rejection":"same tick rejection",(a,b)=>{
                b.Draw(ordinary);a.Draw(routine);bool first=b.Owns&&!a.Owns;
                Time.frameCount++;if(advance)Find.TickManager.TicksGame++;
                a.Face.emote.vomited=true;a.Draw();
                return first&&a.Owns&&!b.Owns&&a.Face.emote.reason==12;
            });
        }
        Check("same tick serious injury replacement",(a,b)=>{
            a.Draw(routine);a.Face.emote.seriousInjury=true;
            a.Draw(routine|1<<5);b.Draw(ordinary);
            return a.Owns&&!b.Owns&&a.Face.emote.reason==19;
        });
        Check("same reason new paired job may claim a freed slot",(a,b)=>{
            b.Draw(ordinary);a.Pawn.Partner=b.Pawn;
            a.Pawn.CurJob=new Job{loadID=1};b.Pawn.CurJob=new Job{loadID=2};a.Draw();
            bool pairWasRejected=!a.Owns&&b.Owns&&a.Face.emote.reason==2;
            b.Pawn.DrawPos=new(-1000,300,1);b.Draw();
            Time.frameCount++;a.Draw();
            bool oldEpisodeStayedRejected=!a.Owns;
            a.Pawn.CurJob=new Job{loadID=3};a.Draw();a.Draw();
            return pairWasRejected&&oldEpisodeStayedRejected&&a.Owns&&!b.Owns;
        });
        Check("unchanged rejected episode stays rejected across repaints",(a,b)=>{
            b.Draw(ordinary);a.Draw(routine);EmoteBudget.Leave(b.Face.emote.ticket);
            Time.frameCount++;a.Draw();a.Draw();
            return !a.Owns&&!b.Owns;
        });
        Check("offscreen episode can reacquire free slot",(a,b)=>{
            a.Draw(ordinary);a.Pawn.DrawPos=new(-1000,300,1);a.Draw();
            bool released=!a.Owns;
            Time.frameCount++;a.Pawn.DrawPos=new(400,300,1);a.Draw();a.Draw();
            return released&&a.Owns&&!b.Owns;
        });
        Check("reserved replacement keeps only caller's slot",(a,b)=>{
            a.Draw(routine);
            ref var t=ref a.Face.emote;
            RatkinEmotes.StageRemovalRequest(ref t.removalRequest,ref t.removalBurstView,ref t.innerRemovalUntil,
                EmoteComposite.ViewGeneration,Find.TickManager.TicksGame,Time.frameCount,ReactionTable.InnerRemoval);
            a.Draw(0);b.Draw(ordinary);
            return a.Face.emote.playingRemoval&&a.Owns&&!b.Owns;
        });
        Check("outcome preemption retains priority",(a,b)=>{
            a.Draw(routine);a.Face.emote.outcome=PersonalOutcomes.Event.FreshCorpse;
            a.Draw();b.Draw(ordinary);
            return a.Face.emote.reason==PersonalOutcomes.WitnessReason&&a.Owns&&!b.Owns;
        });
        return failures==0?0:1;
    }
}
