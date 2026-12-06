using System;
using System.IO;
using System.Text.Json;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

// Non-shipping proof. The marker is written to the exact upload buffer in the
// same frame as source samples. Decode it from Waylith's final framebuffer so
// an async capture cannot accidentally be compared to the next HTML state.
internal sealed class WaylithPresentProof {
    const int MaxFrames=12;
    const int Left=12, Top=14, Cell=5, BitCount=8;
    static readonly (double x,double y)[] anchors={
        (.095,.28),(.16,.28),(.22,.33),(.38,.30),(.42,.44),
        (.62,.25),(.70,.29),(.75,.40),(.84,.40),(.88,.57),(.91,.73),
        (.58,.67),(.74,.74),(.87,.85),(.40,.84),(.18,.85)
    };
    readonly string directory;
    int count;
    int pendingId;
    float next;
    internal WaylithPresentProof(string directory) {
        this.directory=directory;
        Directory.CreateDirectory(directory);
    }
    internal bool Stage(Rect guiBounds,byte[] rgba,int w,int h, bool changed,bool ready,NativePhotoCatalogProof photo=null,int[] photoState=null,bool photoRun=false) {
        if(!changed||!ready||count>=MaxFrames||!Application.isFocused||Time.realtimeSinceStartup<next)return false;
        if(w<400||h<200)return false;
        if(pendingId!=0)throw new InvalidOperationException("Previous capture request not submitted.");
        var a=GUIUtility.GUIToScreenPoint(guiBounds.min);
        var b=GUIUtility.GUIToScreenPoint(guiBounds.max);
        var samples=new int[anchors.Length][]; int overlap=0;
        for(int i=0;i<samples.Length;i++){
            var (fx,fy)=anchors[i];
            int x=(int)(w*fx),y=(int)(h*fy);
            int p=((h-1-y)*w+x)*4;
                        var native=photo?.OwnPixel(x,y);
            samples[i]=native!=null&&native[5]!=0?native:new[]{x,y,rgba[p],rgba[p+1],rgba[p+2],rgba[p+3]};
            if(native!=null&&native[5]==255)overlap++;
        }
        int id=++count;
        for(int k=0;k<BitCount+2;k++) {
            bool on=k==0 || (k>=2 && ((id>>(k-2))&1)!=0);
            for(int x=Left+k*Cell;x<Left+(k+1)*Cell;x++) for(int y=Top;y<Top+Cell;y++) {
                int p=((h-1-y)*w+x)*4;
                rgba[p]=on?(byte)239:(byte)9;rgba[p+1]=on?(byte)19:(byte)212;rgba[p+2]=on?(byte)223:(byte)45;rgba[p+3]=255;
            }
        }
        File.WriteAllText(Path.Combine(directory,$"sample-{id:00}.json"),JsonSerializer.Serialize(new{
            id,hostFrame=Time.frameCount,marker=new[]{Left,Top,Cell,BitCount},bounds=new[]{a.x,a.y,b.x,b.y},w,h,samples,photoState,nativeOpaqueAnchors=overlap
        }));
        if(!photoRun&&(id==1||id==6||id==12)){
            using var raw=File.Create(Path.Combine(directory,$"source-{id:00}.rgba.gz"));
            using var zipped=new System.IO.Compression.GZipStream(raw,System.IO.Compression.CompressionLevel.Fastest);
            zipped.Write(rgba,0,rgba.Length);
        }
        pendingId=id;
        next=Time.realtimeSinceStartup+(photoRun ? .090f : .185f);
        return true;
    }
    internal void RequestAfterDraw(){
        if(pendingId==0)return;
        ScreenCapture.CaptureScreenshot(Path.Combine(directory,$"shot-{pendingId:00}.png"));
        pendingId=0;
    }
}
