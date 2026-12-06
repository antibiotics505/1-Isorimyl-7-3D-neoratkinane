
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using UnityEngine;

namespace RatkinSettingsEntryProof;

internal sealed class NativePhotoCatalogProof : IDisposable {
    readonly int[] clip;
    readonly float scale;
    readonly Dictionary<int,byte[]> pictures=new();
    readonly PhotoWipePixels wipe;
    readonly Texture2D surface;
    internal NativePhotoCatalogProof(string photoFolder,string maskFolder,int width,int height,double dpr,int initial){
        using var photos=JsonDocument.Parse(File.ReadAllText(Path.Combine(photoFolder,"photo-catalog.json")));
        using var masks=JsonDocument.Parse(File.ReadAllText(Path.Combine(maskFolder,"sweep-atlas.json")));
        var p=photos.RootElement;var m=masks.RootElement;
        clip=p.GetProperty("clip").Deserialize<int[]>();
        scale=p.GetProperty("dpr").GetSingle();
        int[] view=p.GetProperty("viewport").Deserialize<int[]>();
        if(clip.Length!=4||view.Length!=2||!clip.AsSpan().SequenceEqual(m.GetProperty("clip").Deserialize<int[]>())||
           !view.AsSpan().SequenceEqual(m.GetProperty("viewport").Deserialize<int[]>())||
           scale!=m.GetProperty("dpr").GetSingle()||Math.Abs(scale-dpr)>.0001||
           Math.Round(view[0]*dpr)!=width||Math.Round(view[1]*dpr)!=height)
            throw new InvalidDataException("Photo catalog and host profile differ");
        int w=clip[2]-clip[0],h=clip[3]-clip[1],columns=m.GetProperty("columns").GetInt32(),count=m.GetProperty("count").GetInt32();
        if(w<=0||h<=0||clip[0]<0||clip[1]<0||clip[2]>width||clip[3]>height||
           columns<1||columns>count||count<2||(long)w*h*count>10000000)
            throw new InvalidDataException("Bad photo atlas bounds");
        var sheet=Read(Path.Combine(maskFolder,"sweep-atlas.png"),out int sw,out int sh);
        if(sw!=w*columns||sh!=h*((count+columns-1)/columns))throw new InvalidDataException("Bad photo atlas dimensions");
        var phase=new byte[count][];
        for(int n=0;n<count;n++){
            var tile=phase[n]=new byte[w*h];
            int left=n%columns*w,bottom=sh-(n/columns+1)*h;
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) tile[y*w+x]=sheet[(bottom+y)*sw+left+x].r;
        }
        // The browser clip also includes transparent margin; exact endpoints choose one image everywhere.
        int center=(h/2)*w+w/2;
        if(phase[0][center]!=0||phase[count-1][center]!=255)throw new InvalidDataException("Missing authored endpoint");
        Array.Clear(phase[0]);Array.Fill(phase[count-1],(byte)255);
        foreach(int i in p.GetProperty("indices").Deserialize<int[]>()){
            var pixels=Read(Path.Combine(photoFolder,$"photo-{i}.png"),out int iw,out int ih);
            if(iw!=w||ih!=h)throw new InvalidDataException("Photo geometry does not match catalog");
            pictures.Add(i,MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray());
        }
        if(!pictures.TryGetValue(initial,out var first))throw new InvalidDataException("Initial photo missing");
        wipe=new PhotoWipePixels(phase,first);
        surface=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        Upload();
    }
    internal NativePhotoCatalogProof(int[] clip,float dpr,int w,int h,Dictionary<int,byte[]> sourced,byte[][] masks,int initial){
        this.clip=clip;scale=dpr;pictures=sourced;
        wipe=new PhotoWipePixels(masks,pictures[initial]);
        surface=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        Upload();
    }
    static Color32[] Read(string file,out int w,out int h)=>Decode(File.ReadAllBytes(file),out w,out h);
    internal static Color32[] Decode(byte[] bytes,out int w,out int h){
        Texture2D image=new(2,2,TextureFormat.RGBA32,false);
        try{
            if(!ImageConversion.LoadImage(image,bytes,false))
                throw new InvalidDataException("Could not decode photo asset");
            w=image.width;h=image.height;return image.GetPixels32();
        }finally{UnityEngine.Object.Destroy(image);}
    }
    internal bool Reset(int source){
        if(!pictures.TryGetValue(source,out var image))return false;
        wipe.Reset(image);Upload();return true;
    }
    internal bool Begin(int next){
        if(!pictures.TryGetValue(next,out var image))return false;
        wipe.Begin(image);return true;
    }
    void Upload(){surface.SetPixelData(wipe.Current,0);surface.Apply(false,false);}
    internal void Present(int phase){if(wipe.Present(phase))Upload();}
    internal int[] OwnPixel(int x,int y){
        if(x<clip[0]||x>=clip[2]||y<clip[1]||y>=clip[3])return null;
        int i=((clip[3]-1-y)*surface.width+x-clip[0])*4;
        var c=wipe.Current;
        return new[]{x,y,(int)c[i],c[i+1],c[i+2],c[i+3]};
    }
    internal void Draw(Rect r)=>GUI.DrawTexture(new Rect(r.x+clip[0]/scale,r.y+clip[1]/scale,(clip[2]-clip[0])/scale,(clip[3]-clip[1])/scale),surface,ScaleMode.StretchToFill,true);
    public void Dispose()=>UnityEngine.Object.Destroy(surface);
}

