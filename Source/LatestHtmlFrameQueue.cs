
using System;
using System.Threading;

namespace SettingsPresentation;

// One pending frame crosses producers and the game thread. After Submit the
// queue owns the bytes. After Take the caller owns and releases a pooled frame.
internal sealed class LatestHtmlFrameQueue {
    internal sealed record Frame(long Generation,long Sequence,int Width,int Height,byte[] Rgba);
    readonly object sync=new();
    readonly int maxWidth,maxHeight;
    readonly Action<byte[]> retire;
    long generation,latest=-1;
    Frame pending;
    bool active;
    internal LatestHtmlFrameQueue(int maxWidth=2048,int maxHeight=1536,Action<byte[]> retire=null){
        if(maxWidth<1||maxHeight<1||maxWidth>4096||maxHeight>4096)throw new ArgumentOutOfRangeException();
        this.maxWidth=maxWidth;this.maxHeight=maxHeight;this.retire=retire;
    }
    internal long Begin(){
        Frame stale;long owner;
        lock(sync){owner=++generation;active=true;latest=-1;stale=pending;pending=null;}
        Retire(stale);return owner;
    }
    internal void End(long owner){
        Frame stale;
        lock(sync){if(owner!=generation)return;active=false;stale=pending;pending=null;}
        Retire(stale);
    }
    internal bool Submit(Frame frame){
        if(frame is null||frame.Width<1||frame.Height<1||frame.Width>maxWidth||frame.Height>maxHeight||
           frame.Rgba==null||frame.Rgba.LongLength!=(long)frame.Width*frame.Height*4)return false;
        Frame stale;
        lock(sync){
            if(!active||frame.Generation!=generation||frame.Sequence<=latest)return false;
            latest=frame.Sequence;stale=pending;pending=frame;
        }
        Retire(stale);return true;
    }
    internal Frame Take(long owner){
        lock(sync){
            if(!active||owner!=generation)return null;
            var next=pending;pending=null;return next;
        }
    }
    void Retire(Frame old){if(old!=null)retire?.Invoke(old.Rgba);}
}

public static class LatestHtmlFrameQueueProof {
    public static void Run(){
        var q=new LatestHtmlFrameQueue(2,2);
        var a=q.Begin();
        LatestHtmlFrameQueue.Frame Make(long g,int seq)=>new(g,seq,2,2,new byte[16]);
        void Require(bool ok){if(!ok)throw new InvalidOperationException("Frame contract check");}
        Require(q.Take(a)==null);Require(q.Submit(Make(a,1)));Require(q.Submit(Make(a,2)));
        Require(!q.Submit(Make(a,1)));Require(q.Take(a).Sequence==2);Require(q.Take(a)==null);
        Require(!q.Submit(Make(a,2)));Require(!q.Submit(new(a,3,2,2,new byte[15])));
        Require(!q.Submit(new(a,3,int.MaxValue,2,new byte[16])));
        q.End(a);Require(!q.Submit(Make(a,3)));Require(q.Take(a)==null);
        var b=q.Begin();Require(b!=a);Require(!q.Submit(Make(a,500)));Require(q.Submit(Make(b,1)));
        q.End(a);Require(q.Take(b).Sequence==1);
        var c=q.Begin();
        System.Threading.Tasks.Parallel.For(0,1000,i=>q.Submit(Make(c,i)));
        Require(q.Take(c).Sequence==999);Require(q.Take(c)==null);
    }
}