
using System;

namespace SettingsPresentation;

// One producer plus one pending and one receiving frame. Exact sizes preserve
// the contract with the texture uploader and cap allocation on slow consumers.
internal sealed class ExactFrameBufferPool {
    readonly object gate=new();
    readonly byte[][] buffers;
    readonly bool[] free;
    internal ExactFrameBufferPool(int bytes,int capacity=3) {
        if(bytes<1||bytes>64*1024*1024||capacity<1||capacity>4||(long)bytes*capacity>64*1024*1024)
            throw new ArgumentOutOfRangeException(nameof(bytes));
        buffers=new byte[capacity][];
        free=new bool[capacity];
        for(int i=0;i<capacity;i++){buffers[i]=new byte[bytes];free[i]=true;}
    }
    internal byte[] Rent() {
        lock(gate)for(int i=0;i<free.Length;i++)if(free[i]){free[i]=false;return buffers[i];}
        return null;
    }
    internal void Return(byte[] buffer) {
        lock(gate)for(int i=0;i<buffers.Length;i++)if(ReferenceEquals(buffers[i],buffer)){
            if(free[i])throw new InvalidOperationException("Double returned browser frame");
            free[i]=true;return;
        }
        throw new ArgumentException("Foreign pooled browser frame",nameof(buffer));
    }
}
public static class ExactFrameBufferPoolProof {
    public static void Run() {
        var pool=new ExactFrameBufferPool(16);
        var q=new LatestHtmlFrameQueue(2,2,pool.Return);
        var g=q.Begin();
        var a=pool.Rent();var b=pool.Rent();var c=pool.Rent();
        if(pool.Rent()!=null)throw new InvalidOperationException("Buffer budget");
        if(!q.Submit(new(g,1,2,2,a))||!q.Submit(new(g,2,2,2,b)))throw new InvalidOperationException("Frame submission");
        var replacement=pool.Rent();
        if(!ReferenceEquals(replacement,a))throw new InvalidOperationException("Stale frame not recycled");
        var taken=q.Take(g);
        if(!ReferenceEquals(taken.Rgba,b))throw new InvalidOperationException("Wrong ownership transition");
        pool.Return(taken.Rgba);pool.Return(c);pool.Return(replacement);
        if(pool.Rent()==null||pool.Rent()==null||pool.Rent()==null||pool.Rent()!=null)
            throw new InvalidOperationException("Frame buffer leaked");
    }
}

