namespace RatkinFacePlaybackTest;

// Builds and notifications run on the game thread. Native visibility requests may read
// the last fully published reference on another thread, without touching a draft.
internal sealed class OutfitPresentation59<T> where T : class {
    object session;
    long cancelEpoch, generation;
    sealed record Publication(object Session,T Value);
    volatile Publication publication;
    internal T Displayed => publication?.Value;
    internal T Requested {get;private set;}
    internal bool Dirty {get;private set;}

    internal T InSession(object current) {
        var snapshot=publication;
        return snapshot!=null&&ReferenceEquals(snapshot.Session,current)?snapshot.Value:null;
    }

    internal void Synchronize(object current,long epoch,Action<T> release) {
        if(ReferenceEquals(session,current)&&cancelEpoch==epoch)return;
        ++generation;
        if(Requested!=null&&!ReferenceEquals(Requested,Displayed))release(Requested);
        Requested=null;
        if(!ReferenceEquals(session,current)){
            var old=Displayed;
            publication=null;
            if(old!=null)release(old);
            session=current;
        }
        cancelEpoch=epoch;
        Dirty=true;
    }

    internal Action Begin(T draft,Action<T> release) {
        long ticket=++generation;
        if(Requested!=null&&!ReferenceEquals(Requested,Displayed))release(Requested);
        Requested=draft;
        Dirty=false;
        var weak=new WeakReference<OutfitPresentation59<T>>(this);
        return ()=>{
            if(weak.TryGetTarget(out var owner)&&owner.generation==ticket)owner.Dirty=true;
        };
    }

    internal void Resolve(T draft,bool complete,bool retainDisplayed,T currentNative,Action<T> release) {
        if(!ReferenceEquals(Requested,draft))return;
        if(!complete&&retainDisplayed&&Displayed!=null)return;
        var previous=Displayed;
        publication=new(session,complete?draft:currentNative);
        if(complete){++generation;Dirty=false;}
        if(previous!=null&&!ReferenceEquals(previous,Displayed))release(previous);
    }
}
