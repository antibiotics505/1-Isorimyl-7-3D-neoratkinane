using System;
using System.IO;
using System.Text.Json;
using UnityEngine;

namespace RatkinSettingsEntryProof;

internal sealed class CachedMaskPhotoProof : IDisposable {
    readonly int[] clip;
    readonly float dpr;
    readonly byte[][] masks;
    readonly Color32[] from,to,output;
    readonly Texture2D composite;
    int phase=-1;
    internal CachedMaskPhotoProof(string fromPath,string maskPath,int n){
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(maskPath,"sweep-atlas.json")));
        var m=doc.RootElement;
        clip=JsonSerializer.Deserialize<int[]>(m.GetProperty("clip")); dpr=m.GetProperty("dpr").GetSingle();
        int w=clip[2]-clip[0],h=clip[3]-clip[1],cols=m.GetProperty("columns").GetInt32();
        int frames=m.GetProperty("count").GetInt32();
        if(w<1||h<1||w*h*frames>10000000||frames<2)throw new InvalidDataException("Bad cached mask geometry");
        from=Pixels(Path.Combine(fromPath,"preview-layer-0.png"),out var fw,out var fh);
        to=Pixels(Path.Combine(fromPath,"preview-layer-23.png"),out var tw,out var th);
        var source=Pixels(Path.Combine(maskPath,"sweep-atlas.png"),out var mw,out var mh);
        if(fw!=w||tw!=w||fh!=h||th!=h||cols*w!=mw||((frames+cols-1)/cols)*h!=mh)
            throw new InvalidDataException("Mask and photo do not share physical bounds");
        masks=new byte[frames][];
        for(int i=0;i<frames;i++){
            byte[] plane=new byte[w*h];masks[i]=plane;
            int left=i%cols*w, bottom=mh-(i/cols+1)*h;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                plane[y*w+x]=source[(bottom+y)*mw+left+x].r;
        }
        output=new Color32[w*h];
        composite=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        SetPhase(n);
    }
    static Color32[] Pixels(string path,out int w,out int h){
        var tmp=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try{
            if(!ImageConversion.LoadImage(tmp,File.ReadAllBytes(path),false))throw new InvalidDataException("Bad texture");
            w=tmp.width;h=tmp.height;return tmp.GetPixels32();
        }finally{UnityEngine.Object.Destroy(tmp);}
    }
    static byte Blend(byte a,byte b,int t)=> (byte)((a*(255-t)+b*t+127)/255);
    internal void SetPhase(int n){
        n=Math.Clamp(n,0,masks.Length-1);if(n==phase)return;
        var mask=masks[n];
        for(int i=0;i<mask.Length;i++){
            var a=from[i];var b=to[i];int t=mask[i];
            output[i]=t==0?a:t==255?b:new Color32(Blend(a.r,b.r,t),Blend(a.g,b.g,t),Blend(a.b,b.b,t),Blend(a.a,b.a,t));
        }
        composite.SetPixelData(output,0);composite.Apply(false,false);phase=n;
    }
    internal void Draw(Rect r){
        GUI.DrawTexture(new Rect(r.x+clip[0]/dpr,r.y+clip[1]/dpr,(clip[2]-clip[0])/dpr,(clip[3]-clip[1])/dpr),composite,ScaleMode.StretchToFill,true);
    }
    public void Dispose(){if(composite!=null)UnityEngine.Object.Destroy(composite);}
}
