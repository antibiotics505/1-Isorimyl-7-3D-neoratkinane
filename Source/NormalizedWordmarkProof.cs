
using System;
using System.IO;
using System.Text.Json;
using UnityEngine;

namespace RatkinSettingsEntryProof;

internal sealed class NormalizedWordmarkProof : IDisposable {
    readonly Texture2D atlas;
    readonly int w,h,pad,columns,duration;
    readonly int[] start;
    readonly int fixedPhase;
    readonly double began=Time.realtimeSinceStartupAsDouble;
    internal NormalizedWordmarkProof(string root,int fixedPhase){
        using var j=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"master-atlas.json")));
        var m=j.RootElement;
        w=m.GetProperty("w").GetInt32();h=m.GetProperty("h").GetInt32();
        pad=m.GetProperty("pad").GetInt32();columns=m.GetProperty("columns").GetInt32();
        start=m.GetProperty("startUs").Deserialize<int[]>();duration=m.GetProperty("durationUs").GetInt32();
        if(w<1||h<1||pad<1||columns<1||duration<1||start==null||start.Length<2||start.Length>120||fixedPhase>=start.Length)
            throw new InvalidDataException("Invalid normalized title manifest");
        this.fixedPhase=fixedPhase;
        atlas=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        if(!ImageConversion.LoadImage(atlas,File.ReadAllBytes(Path.Combine(root,"master-atlas.png")),true)||
           atlas.width!=m.GetProperty("width").GetInt32()||atlas.height!=m.GetProperty("height").GetInt32()){
            UnityEngine.Object.Destroy(atlas);throw new InvalidDataException("Invalid normalized title atlas");
        }
        atlas.filterMode=FilterMode.Bilinear;
    }
    internal void Draw(Rect dst){
        int i=fixedPhase;
        if(i<0){
            int phase=(int)(((Time.realtimeSinceStartupAsDouble-began)*1_000_000)%duration);
            i=Array.BinarySearch(start,phase);
            if(i<0)i=Math.Max(0,(~i)-1);
        }
        int pitchX=w+2*pad,pitchY=h+2*pad;
        var uv=new Rect((i%columns*pitchX+pad)/(float)atlas.width,
            1-(i/columns*pitchY+pad+h)/(float)atlas.height,w/(float)atlas.width,h/(float)atlas.height);
        GUI.DrawTextureWithTexCoords(dst,atlas,uv,true);
    }
    public void Dispose()=>UnityEngine.Object.Destroy(atlas);
}

