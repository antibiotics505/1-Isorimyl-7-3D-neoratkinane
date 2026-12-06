using UnityEngine;
namespace RatkinFacePlaybackTest;

// One reservation per currently presented episode. Equal-priority episodes keep their places.
internal static class EmoteBudget
{
    internal sealed class Ticket {
        internal int Pawn, Start, Priority, LastFrame;
        internal bool Rejected, Routine;
        internal Vector2 ScreenCenter;
    }
    static readonly List<Ticket> active=new(12);
    static int checkedFrame=-1, lastLimit;
    internal static void Reset(){active.Clear();checkedFrame=-1;}
    static int Weakest(){
        int at=0;float mostCrowded=float.PositiveInfinity;
        for(int i=0;i<active.Count;i++){
            float nearest=float.PositiveInfinity;
            for(int j=0;j<active.Count;j++)if(i!=j)nearest=Mathf.Min(nearest,(active[i].ScreenCenter-active[j].ScreenCenter).sqrMagnitude);
            if(i==0 || active[i].Priority<active[at].Priority || (active[i].Priority==active[at].Priority && (nearest<mostCrowded || (nearest==mostCrowded && active[i].Start>active[at].Start)))){
                at=i;mostCrowded=nearest;
            }
        }
        return at;
    }
    static void Reject(int index){active[index].Rejected=true;active.RemoveAt(index);}
    internal static void Refresh(){
        int frame=Time.frameCount,limit=Math.Clamp(PlaybackMod.Preferences?.MaxEmotes??5,1,12);
        if(frame==checkedFrame && limit==lastLimit)return;
        checkedFrame=frame;lastLimit=limit;
        for(int i=active.Count-1;i>=0;i--)if(frame-active[i].LastFrame>1)active.RemoveAt(i);
        while(active.Count>limit)Reject(Weakest());
    }
    internal static bool Admit(ref Ticket ticket,int pawn,int start,int row,bool severe,Vector2 center){
        Refresh();
        if(ticket?.Start!=start){
            if(ticket!=null)active.Remove(ticket);
            ticket??=new Ticket();
            ticket.Pawn=pawn;ticket.Start=start;ticket.Rejected=false;ticket.Routine=PersonalOutcomes.Work(row);
            ticket.Priority=severe || row==12?3:row==PersonalOutcomes.WitnessReason?2:row is 7 or 8 or 10 or 11 or 19?2:ticket.Routine?0:row<=12?1:0;
        }
        if(ticket.Rejected)return false;
        ticket.LastFrame=Time.frameCount;ticket.ScreenCenter=center;
        if(active.Contains(ticket))return true;
        if(ticket.Routine && !severe){
            int work=0, quota=(lastLimit+1)/2;
            foreach(var t in active)if(t.Routine && ++work>=quota){ticket.Rejected=true;return false;}
        }
        if(active.Count>=lastLimit){
            // Crowding only matters if this episode can displace a lower priority.
            int i=0;
            while(i<active.Count && active[i].Priority>=ticket.Priority)i++;
            if(i==active.Count){ticket.Rejected=true;return false;}
            Reject(Weakest());
        }
        active.Add(ticket);return true;
    }
    internal static bool TryAdmitRemoval(ref Ticket ticket,int pawn,int oldStart,int start,Vector2 center){
        Refresh();
        bool replacing=ticket!=null&&ticket.Pawn==pawn&&ticket.Start==oldStart&&active.Contains(ticket);
        if(!replacing){
            if(active.Count>=lastLimit||ticket!=null&&active.Contains(ticket))return false;
            if(ticket==null||ticket.Pawn!=pawn)ticket=new Ticket();
            active.Add(ticket);
        }
        ticket.Pawn=pawn;ticket.Start=start;ticket.Rejected=false;ticket.Routine=false;ticket.Priority=1;
        ticket.LastFrame=Time.frameCount;ticket.ScreenCenter=center;
        return true;
    }
    internal static bool Owns(int pawn){foreach(var t in active)if(t.Pawn==pawn)return true;return false;}
    internal static void Leave(Ticket t){if(t!=null)active.Remove(t);}
}
