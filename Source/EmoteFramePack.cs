using System.Buffers;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Runtime.InteropServices;
using System.Buffers.Binary;
using System.IO.Compression;

namespace RatkinFacePlaybackTest;

// Four 256px source frames per page. Top-down RGBA matches Waylith's native upload order.
internal sealed class EmoteFramePack
{
    internal const int Size = 576, Levels = 5;
    readonly string path;
    readonly bool compact;
    readonly int[] offsets;
    internal readonly int First, Count, ArtSide;
    readonly int dataStart;

    internal EmoteFramePack(string path, int row, int played)
    {
        using var file = File.OpenRead(path);
        Span<byte> header = stackalloc byte[20];
        file.ReadExactly(header);
        compact=header[..4].SequenceEqual("RHD4"u8);
        if ((!compact && !header[..4].SequenceEqual("RHD3"u8)) || Number(header[4..]) != row)
            throw new InvalidDataException("Wrong HD row");
        Count = Number(header[8..]);
        First = Number(header[12..]);
        ArtSide=Number(header[16..]);
        if (ArtSide is < 1 or > 62) throw new InvalidDataException("Invalid legacy art extent");
        if (Count is < 1 or > 2048 || played < 1 || First < 0 || First > Count-played)
            throw new InvalidDataException("Wrong HD frame range");
        offsets = new int[(Count+3)/4+2];
        Span<byte> value = stackalloc byte[4];
        for (int i=0; i<offsets.Length; i++){
            file.ReadExactly(value);
            offsets[i] = Number(value);
            if (i==0 ? offsets[i]!=0 : offsets[i]<=offsets[i-1] || offsets[i]-offsets[i-1]>2_000_000)
                throw new InvalidDataException("Invalid HD page index");
        }
        dataStart = checked((int)file.Position);
        if (file.Length != dataStart+(long)offsets[^1]) throw new InvalidDataException("Truncated HD pack");
        this.path = path;
    }

    // The existing shader places a 60px window one pixel inside its 62px logical tile.
    // The first 30 source rows filled 60px. Subsequent assets filled 58px with an extra margin.
    internal (float x,float y,float scale) Tile(int frame,bool startup)
    {
        int oldSide=ArtSide;
        int size=startup ? Size/2 : Size;
        if(startup)frame=0;
        float sourcePerOldPixel=256f/oldSide, oldMargin=(62-oldSide)/2f;
        float inset=16-oldMargin*sourcePerOldPixel;
        return (((frame%2)*288+inset)/size,((frame%4/2)*288+inset)/size,62*sourcePerOldPixel/size);
    }

    static int Number(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadInt32LittleEndian(data);

    // Restore the vertical predictor then the preceding frame. Transparent gutters stay untouched.
    static void Restore(byte[] atlas, int level, int frames)
    {
        int width = Size >> level, side = 256 >> level, pad = 16 >> level;
        int stride = width * 4, cell = width / 2, previous = 0;
        for (int k=0; k<frames; k++){
            int origin = ((k/2*cell+pad)*width+k%2*cell+pad)*4;
            for (int y=1; y<side; y++)
                Add(atlas,origin+y*stride,origin+(y-1)*stride,side*4);
            if (k!=0)
                for (int y=0; y<side; y++)
                    Add(atlas,origin+y*stride,previous+y*stride,side*4);
            previous=origin;
        }
    }

    static void Add(byte[] b, int target, int predictor, int length)
    {
        int i=0, step=System.Numerics.Vector<byte>.Count;
        for (; i<=length-step; i+=step){
            var value = new System.Numerics.Vector<byte>(b,target+i);
            var prior = new System.Numerics.Vector<byte>(b,predictor+i);
            (value+prior).CopyTo(b,target+i);
        }
        for (; i<length; i++) b[target+i]=unchecked((byte)(b[target+i]+b[predictor+i]));
    }

    // Each level is coded losslessly in four planes. Level 0 has the original page
    // predictor. Lower levels store signed modulo-256 corrections to a cheap 2x box.
    static void Interleave(byte[] planes, byte[] result)
    {
        int n=result.Length/4,i=0;
        if(Sse2.IsSupported){
            ref byte p=ref planes[0], dst=ref result[0];
            for(;i<=n-16;i+=16){
                var r=Vector128.LoadUnsafe(ref p,(nuint)i);
                var g=Vector128.LoadUnsafe(ref p,(nuint)(n+i));
                var b=Vector128.LoadUnsafe(ref p,(nuint)(2*n+i));
                var a=Vector128.LoadUnsafe(ref p,(nuint)(3*n+i));
                var rg0=Sse2.UnpackLow(r,g).AsUInt16(); var rg1=Sse2.UnpackHigh(r,g).AsUInt16();
                var ba0=Sse2.UnpackLow(b,a).AsUInt16(); var ba1=Sse2.UnpackHigh(b,a).AsUInt16();
                Sse2.UnpackLow(rg0,ba0).AsByte().StoreUnsafe(ref dst,(nuint)(4*i));
                Sse2.UnpackHigh(rg0,ba0).AsByte().StoreUnsafe(ref dst,(nuint)(4*i+16));
                Sse2.UnpackLow(rg1,ba1).AsByte().StoreUnsafe(ref dst,(nuint)(4*i+32));
                Sse2.UnpackHigh(rg1,ba1).AsByte().StoreUnsafe(ref dst,(nuint)(4*i+48));
            }
        }
        for(;i<n;i++)for(int c=0;c<4;c++)result[4*i+c]=planes[c*n+i];
    }

    static uint Average(uint a,uint b) => (a|b)-(((a^b)&0xfefefefeu)>>1);
    static uint AddChannels(uint a,uint b) =>
        (((a&0x00ff00ffu)+(b&0x00ff00ffu))&0x00ff00ffu) |
        (((a&0xff00ff00u)+(b&0xff00ff00u))&0xff00ff00u);
    static void RestoreMip(byte[] larger,byte[] mip,int width)
    {
        var src=MemoryMarshal.Cast<byte,uint>(larger.AsSpan());
        var dst=MemoryMarshal.Cast<byte,uint>(mip.AsSpan());
        int stride=width*2;
        for(int y=0;y<width;y++){
            int top=y*2*stride,bottom=top+stride;
            for(int x=0;x<width;x++){
                int dx=2*x;
                uint pred=Average(Average(src[top+dx],src[top+dx+1]),Average(src[bottom+dx],src[bottom+dx+1]));
                int at=y*width+x;
                dst[at]=AddChannels(dst[at],pred);
            }
        }
    }

    internal byte[][] ReadPage(int page) => ReadInto(page,null);

    internal byte[][] ReadInto(int page,byte[][] reuse)
    {
        using var file = File.OpenRead(path);
        bool startup=page==-1;
        file.Position = dataStart + offsets[startup ? offsets.Length-2 : page];
        using Stream stream = compact ? new BrotliStream(file,CompressionMode.Decompress) : new ZLibStream(file,CompressionMode.Decompress);
        byte[] scratch=compact ? ArrayPool<byte>.Shared.Rent((startup?Size/2:Size)*(startup?Size/2:Size)*4) : null;
        try{
        var levels = reuse ?? new byte[Levels][];
        for (int i=0; i<Levels; i++){
            int width=(startup ? Size/2 : Size)>>i;
            levels[i]??=GC.AllocateUninitializedArray<byte>(width*width*4);
            if(compact){
                stream.ReadExactly(scratch.AsSpan(0,levels[i].Length));
                Interleave(scratch,levels[i]);
                if(i>0)RestoreMip(levels[i-1],levels[i],width);
                else if(!startup)Restore(levels[i],i,Math.Min(4,Count-4*page));
            } else{
                stream.ReadExactly(levels[i]);
                if(!startup)Restore(levels[i],i,Math.Min(4,Count-4*page));
            }
        }
        if (stream.ReadByte()!=-1) throw new InvalidDataException("Oversized HD page");
        return levels;
        }finally{if(scratch!=null)ArrayPool<byte>.Shared.Return(scratch);}
    }
}
