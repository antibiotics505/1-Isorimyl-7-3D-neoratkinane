using UnityEngine;
using Verse;
using LoadedTextureFormat = Waylith.Rendering.LoadedTextureFormat;
using Object = UnityEngine.Object;

namespace RatkinFacePlaybackTest;

internal static class NativeEmotePages
{
    sealed class Entry
    {
        internal int Row, Page;
        internal Texture2D Texture;
        internal long Used; internal int WorldFrame=-1;
        internal int Next;
        internal Task<byte[][]> Ahead;
    }

    // Keep at most one reusable full page per admitted slot. A new map/quality gets a new pool.
    // A retired worker can only return bytes to the generation that issued its read.
    sealed class Buffers
    {
        readonly Stack<byte[][]> full=new(12), first=new(1);
        int limit=1;
        internal void SetLimit(int value){
            if(value==limit)return;
            lock(full){
                limit=value;
                while(full.Count>value)full.Pop();
            }
        }
        internal byte[][] Read(EmoteFramePack pack,int page){
            var stack=page<0 ? first : full;
            byte[][] reuse;
            lock(stack)reuse=stack.Count>0 ? stack.Pop() : null;
            return pack.ReadInto(page,reuse);
        }
        internal void Return(byte[][] levels,bool startup){
            var stack=startup ? first : full;
            lock(stack)if(stack.Count<(startup?1:limit))stack.Push(levels);
        }
    }

    static Buffers buffers = new();
    static readonly List<Entry> cache=new(12);
    static readonly Dictionary<int,EmoteFramePack> packs=new();
    static readonly HashSet<int> unavailable=new();
    // Workers only read our own file and reconstruct bytes. Unity/GPU work stays on the render thread.
    static readonly TaskScheduler workers = new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default,2).ConcurrentScheduler;
    static long clock;
    static int outstanding;
    static string directory;
    internal static bool Enabled { get; private set; }

    internal static void BindPixels(Waylith.Rendering.Texture2D texture,int size,byte[][] levels) =>
        texture.ReplaceCpuData(size,size,LoadedTextureFormat.Rgba32,levels,EmoteFramePack.Levels,false,upload:false);

    internal static void Select(bool high, string root)
    {
        Clear();
        directory=Path.Combine(root,"EmoteHD");
        Enabled=high && Directory.Exists(directory);
    }

    internal static void Clear()
    {
        foreach(var e in cache) Object.Destroy(e.Texture);
        cache.Clear(); packs.Clear(); unavailable.Clear(); buffers=new Buffers();
    }

    internal static bool Trim(int capacity)
    {
        while(cache.Count>capacity){
            int oldest=-1,frame=Time.frameCount;
            for(int i=0;i<cache.Count;i++)
                if(cache[i].WorldFrame!=frame&&(oldest<0||cache[i].Used<cache[oldest].Used))oldest=i;
            if(oldest<0)return false;
            Object.Destroy(cache[oldest].Texture);
            cache.RemoveAt(oldest);
        }
        return true;
    }

    internal static void Pin(Texture2D texture)
    {
        if(!Enabled)return;
        foreach(var e in cache)if(ReferenceEquals(e.Texture,texture)){
            e.WorldFrame=Time.frameCount;
            return;
        }
    }

    internal static bool TryGet(int row, int phase, int capacity, out Texture2D texture, out Vector4 tile, bool readyOnly=false)
    {
        texture=null;tile=default;
        if(!Enabled || unavailable.Contains(row))return false;
        buffers.SetLimit(capacity);
        try{
            if(!packs.TryGetValue(row,out var pack)){
                if(readyOnly)return false;
                pack=new EmoteFramePack(Path.Combine(directory,$"{row:D2}.rhd"),row,ReactionTable.Ends[row].Length);
                packs.Add(row,pack);
            }
            int frame=pack.First+phase,page=frame/4;
            Entry found=null;
            Task<byte[][]> ahead=null;
            foreach(var e in cache){
                if(e.Row!=row)continue;
                if(e.Page==page)found=e;
            }
            // A cold reaction needs only the exact first frame. Upload that smaller page now,
            // and decode the first four-frame page on a worker before the phase advances.
            if(phase==0 && found==null){
                page=-1;
                foreach(var e in cache)if(e.Row==row && e.Page==page){found=e;break;}
            }
            if(found==null){
                foreach(var e in cache){
                    if(e.Row==row && e.Next==page && e.Ahead!=null){ahead=e.Ahead;break;}
                }
                if((readyOnly && ahead?.IsCompletedSuccessfully!=true)||!Trim(capacity-1))return false;
                if(ahead!=null){
                    foreach(var e in cache)if(ReferenceEquals(e.Ahead,ahead)){e.Ahead=null;break;}
                }
                var pool=buffers;
                var bytes=ahead==null ? pool.Read(pack,page) : ahead.GetAwaiter().GetResult();
                var gpu=new Texture2D(2,2,TextureFormat.RGBA32,1,false,true);
                try{
                    // Waylith's native byte arrays are in file row order (top to bottom).
                    int size=page==-1 ? EmoteFramePack.Size/2 : EmoteFramePack.Size;
                    BindPixels(gpu.CoreTexture,size,bytes);
                    gpu.Apply(false,true);
                    // Host copies each mip to its own Vulkan staging buffer during Apply, then drops CPU levels.
                    // Fail closed on a host that retains a readable copy.
                    if(gpu.CoreTexture.CpuData?.HasData!=true)pool.Return(bytes,page==-1);
                    gpu.filterMode=FilterMode.Trilinear;gpu.wrapMode=TextureWrapMode.Clamp;
                }catch{Object.Destroy(gpu);throw;}
                found=new Entry{Row=row,Page=page,Texture=gpu};
                cache.Add(found);
                int next=page==-1 ? pack.First/4 : page+1;
                if(next*4>=pack.First+ReactionTable.Ends[row].Length)next=pack.First/4;
                if(next!=page && Volatile.Read(ref outstanding)<capacity){
                    found.Next=next;
                    Interlocked.Increment(ref outstanding);
                    found.Ahead=Task.Factory.StartNew(()=>{
                        try{return pool.Read(pack,next);}
                        finally{Interlocked.Decrement(ref outstanding);}
                    },CancellationToken.None,TaskCreationOptions.DenyChildAttach,workers);
                    // Observe failure even when the ticket ends before the next page is requested.
                    found.Ahead.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                }
            }
            found.Used=++clock;
            texture=found.Texture;
            var uv=pack.Tile(frame,found.Page==-1);
            tile=new Vector4(uv.x,uv.y,uv.scale,uv.scale);
            return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){
            unavailable.Add(row);
            Log.Warning($"[Ratkin3D] HD row {row} could not be read; using the existing atlas. {ex.Message}");
            return false;
        }
    }
}
