using System;

namespace SettingsPresentation;

// CEF's software offscreen paint exposes BGRA bytes in top-left scan-line order,
// valid only for the duration of the callback. The game texture consumes owned
// RGBA bytes in bottom-left order. Take a full frame so dropping an older paint
// never loses its dirty rectangles.
internal static class BrowserPaintPixels {
    internal static void CopyBgraTopDownToRgbaBottomUp(
        ReadOnlySpan<byte> source, Span<byte> destination, int width, int height, bool premultiplied)
        => CopyRegionBgraTopDownToRgbaBottomUp(source,destination,width,height,premultiplied,0,0,width,height);

    internal static void CopyRegionBgraTopDownToRgbaBottomUp(
        ReadOnlySpan<byte> source, Span<byte> destination, int width, int height, bool premultiplied,
        int left, int top, int right, int bottom)
    {
        if(width<1||height<1||width>4096||height>4096)throw new ArgumentOutOfRangeException();
        int rowBytes=width*4, size=rowBytes*height;
        if(source.Length!=size||destination.Length!=size||source.Overlaps(destination))
            throw new ArgumentException("Expected distinct, exactly sized pixel buffers");
        if(left<0||top<0||right>width||bottom>height||left>=right||top>=bottom)
            throw new ArgumentOutOfRangeException(nameof(left));
        for(int y=top;y<bottom;y++){
            int read=y*rowBytes, write=(height-1-y)*rowBytes;
            for(int x=left*4;x<right*4;x+=4){
                byte b=source[read+x], g=source[read+x+1], r=source[read+x+2], a=source[read+x+3];
                if(premultiplied && a!=255){
                    if(a==0){r=0;g=0;b=0;}
                    else{r=Straight(r,a);g=Straight(g,a);b=Straight(b,a);}
                }
                destination[write+x]=r;
                destination[write+x+1]=g;
                destination[write+x+2]=b;
                destination[write+x+3]=a;
            }
        }
    }
    static byte Straight(int c,int a)=>(byte)Math.Min(255,(c*255+a/2)/a);
}

public static class BrowserPaintPixelsProof {
    public static void Run(){
        byte[] bgra={0,10,100,255, 0,64,128,128, 200,20,5,255, 15,3,8,0};
        var rgba=new byte[16];
        BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(bgra,rgba,2,2,true);
        byte[] expected={5,20,200,255, 0,0,0,0, 100,10,0,255, 255,128,0,128};
        if(!rgba.AsSpan().SequenceEqual(expected))throw new InvalidOperationException("premultiplied/scanline conversion");
        BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(bgra,rgba,2,2,false);
        byte[] straight={5,20,200,255, 8,3,15,0, 100,10,0,255, 128,64,0,128};
        if(!rgba.AsSpan().SequenceEqual(straight))throw new InvalidOperationException("straight alpha conversion");
        Reject(()=>BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(bgra,bgra,2,2,false));
        Reject(()=>BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(bgra,rgba,1,2,false));
        var random=new Random(1351);
        const int w=77,h=61;
        var changing=new byte[w*h*4];
        random.NextBytes(changing);
        var regionFrame=new byte[changing.Length];
        var reference=new byte[changing.Length];
        BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(changing,regionFrame,w,h,true);
        for(int i=0;i<100;i++){
            int left=random.Next(w),right=random.Next(left+1,w+1),top=random.Next(h),bottom=random.Next(top+1,h+1);
            for(int y=top;y<bottom;y++)random.NextBytes(changing.AsSpan((y*w+left)*4,(right-left)*4));
            BrowserPaintPixels.CopyRegionBgraTopDownToRgbaBottomUp(changing,regionFrame,w,h,true,left,top,right,bottom);
            BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(changing,reference,w,h,true);
            if(!reference.AsSpan().SequenceEqual(regionFrame))throw new InvalidOperationException("partial update mismatch");
        }
        Reject(()=>BrowserPaintPixels.CopyRegionBgraTopDownToRgbaBottomUp(changing,regionFrame,w,h,true,0,0,0,1));
    }
    static void Reject(Action action){
        try{action();}
        catch(ArgumentException){return;}
        throw new InvalidOperationException("invalid buffer accepted");
    }
}
