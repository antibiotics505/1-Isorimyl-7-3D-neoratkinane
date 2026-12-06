using System.IO.Compression;
using System.Text.Json;
using System.Threading.Channels;

namespace SettingsPresentation;

// A manifest maps provider-local shot IDs to a recorded timeline. Files open only on selection.
// Each film is a zip of sRGB RGBA frames, stored bottom-up for direct texture upload.
internal interface IFilmStream : IDisposable { bool Failed {get;} bool Take(out FilmStream.Frame frame); }
internal sealed class FilmCatalog : IDisposable {
    readonly string manifest;
    readonly CancellationTokenSource lifetime=new();
    Task<Dictionary<string,string>> read;
    internal FilmCatalog(string manifest){this.manifest=manifest;}
    internal async Task<string> Resolve(string shot,CancellationToken token){
        Task<Dictionary<string,string>> pending;
        lock(this) pending=read??=Read(lifetime.Token);
        var entries=await pending.WaitAsync(token).ConfigureAwait(false);
        if(entries==null || !entries.TryGetValue(shot,out var relative) || string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative))return null;
        string root=Path.GetDirectoryName(Path.GetFullPath(manifest))+Path.DirectorySeparatorChar;
        string file=Path.GetFullPath(relative,root);
        return file.StartsWith(root,StringComparison.Ordinal)?file:null;
    }
    async Task<Dictionary<string,string>> Read(CancellationToken token){
        using var file=File.OpenRead(manifest);
        return await JsonSerializer.DeserializeAsync<Dictionary<string,string>>(file,cancellationToken:token).ConfigureAwait(false);
    }
    public void Dispose(){lock(this){lifetime.Cancel();}}
}
internal sealed class FilmStream : IFilmStream {
    internal static int ActiveReaders;
    internal sealed class Header {
        public int Width {get;set;} public int Height {get;set;}
        public int[] Milliseconds {get;set;} public int CutInMs {get;set;} public string Plate {get;set;}
    }
    internal sealed record Frame(int Width,int Height,byte[] Pixels,int Duration,int Position,string Plate=null);
    readonly CancellationTokenSource cancel=new();
    readonly Channel<Frame> frames=Channel.CreateBounded<Frame>(2);
    readonly Task reader;
    public bool Failed => reader.IsCompleted && frames.Reader.Completion.IsCompleted;
    internal FilmStream(string manifest,string shot,double phaseMs) : this(new FilmCatalog(manifest),shot,phaseMs,true) {}
    internal FilmStream(FilmCatalog catalog,string shot,double phaseMs,bool ownsCatalog=false) {
        reader=Task.Run(async ()=>{
            Interlocked.Increment(ref ActiveReaders);
            try {
                var ct=cancel.Token;
                string file=await catalog.Resolve(shot,ct);
                if(file==null)return;
                ct.ThrowIfCancellationRequested();
                using var archive=ZipFile.OpenRead(file);
                using var headerFile=archive.GetEntry("timeline.json")?.Open();
                if(headerFile==null)return;
                var h=JsonSerializer.Deserialize<Header>(headerFile);
                if(h==null||h.Width<1||h.Height<1||h.Width>1280||h.Height>1280||h.Milliseconds is not {Length:>0 and <=1800}||h.Milliseconds.Any(t=>t<1||t>60000))return;
                int size=checked(h.Width*h.Height*4),index=0;
                double start=(phaseMs<0?Math.Max(0,h.CutInMs):phaseMs)%h.Milliseconds.Sum();
                while(start>=h.Milliseconds[index]) start-=h.Milliseconds[index++];
                int position=h.Milliseconds.Take(index).Sum()+(int)start;
                while(!ct.IsCancellationRequested) {
                    await frames.Writer.WaitToWriteAsync(ct);
                    var entry=archive.GetEntry(index.ToString("D4")+".rgba");
                    if(entry==null||entry.Length!=size)return;
                    byte[] pixels=System.Buffers.ArrayPool<byte>.Shared.Rent(size);
                    try {
                        using(var src=entry.Open())src.ReadExactly(pixels,0,size);
                        ct.ThrowIfCancellationRequested();
                        await frames.Writer.WriteAsync(new(h.Width,h.Height,pixels,h.Milliseconds[index]-(int)start,position,h.Plate),ct);
                        pixels=null;
                    } finally { Return(pixels); }
                    position+=h.Milliseconds[index]-(int)start;start=0;
                    if(h.Milliseconds.Length==1)return;
                    index=(index+1)%h.Milliseconds.Length;if(index==0)position=0;
                }
            } catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or OperationCanceledException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                // Optional media can be absent, removed or malformed; the settings session survives.
            } finally { if(ownsCatalog)catalog.Dispose();frames.Writer.TryComplete();Interlocked.Decrement(ref ActiveReaders); }
        });
    }
    internal static void Return(byte[] pixels) { if(pixels!=null)System.Buffers.ArrayPool<byte>.Shared.Return(pixels); }
    public bool Take(out Frame frame)=>frames.Reader.TryRead(out frame);
    public void Dispose() {
        cancel.Cancel();
        _=reader.ContinueWith(_=>{
            while(frames.Reader.TryRead(out var frame))Return(frame.Pixels);
            cancel.Dispose();
        },TaskScheduler.Default);
    }
}

internal sealed class PrintDissolve : IDisposable {
    byte[] rank;int rankWidth,rankHeight;
    void Prepare(int w,int h){
        if(w==rankWidth && h==rankHeight)return;
        if(rank==null || rank.Length<w*h){
            if(rank!=null)System.Buffers.ArrayPool<byte>.Shared.Return(rank);
            rank=System.Buffers.ArrayPool<byte>.Shared.Rent(w*h);
        }
        rankWidth=w;rankHeight=h;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float dx=((x+((y/10&1)*5))%10-4.5f)/5f,dy=(y%10-4.5f)/5f;
            float threshold=(dx*dx+dy*dy)*.30f+.4f*x/Math.Max(1,w-1);
            rank[y*w+x]=(byte)Math.Clamp((int)(255*threshold),0,254);
        }
    }
    public void Dispose(){if(rank!=null)System.Buffers.ArrayPool<byte>.Shared.Return(rank);rank=null;rankWidth=rankHeight=0;}
    // The same spatial threshold is used at each menu size. Both endpoints are exact.
    internal void Blend(byte[] old,int oldW,int oldH,byte[] next,int w,int h,byte[] dst,float t) {
        if(t>=1){Buffer.BlockCopy(next,0,dst,0,w*h*4);return;}
        if(t<=0 && w==oldW && h==oldH){Buffer.BlockCopy(old,0,dst,0,w*h*4);return;}
        Prepare(w,h);
        var src=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,uint>(next);
        var baseImage=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,uint>(old);
        var output=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,uint>(dst.AsSpan());
        int level=(int)(t*255);
        if(w==oldW && h==oldH){
            for(int i=0;i<w*h;i++)output[i]=rank[i]<level?src[i]:baseImage[i];
            return;
        }
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int i=y*w+x,j=y*oldH/h*oldW+x*oldW/w;
            output[i]=rank[i]<level?src[i]:baseImage[j];
        }
    }
}
