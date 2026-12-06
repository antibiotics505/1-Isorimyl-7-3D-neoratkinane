using System;
using System.IO;
using System.Text.Json;
using UnityEngine;

namespace RatkinSettingsEntryProof;

// Isolated trial: authored animation stored once as a texture; Waylith only
// selects a source rect and composites it. No HTML rasterization for the wordmark.
internal sealed class PhysicalWordmarkAtlasProof : IDisposable {
    readonly Texture2D atlas;
    readonly int[] p,start;
    readonly int columns,duration; readonly float scale;
    readonly float began=Time.realtimeSinceStartup;
    int fixedPhase;
    readonly string tracePath=Environment.GetEnvironmentVariable("RATKIN_TITLE_ATLAS_TRACE_QA")=="1"?
        Environment.GetEnvironmentVariable("RATKIN_ENTRY_RUN"):null;
    readonly System.Collections.Generic.List<int[]> trace=new();
    int previousPhase=-1;
    bool traceWritten;
    internal PhysicalWordmarkAtlasProof(string root,int frame,int w,int h,double requestedScale) {
        using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"sweep-atlas.json")));
        var m=json.RootElement;
        p=JsonSerializer.Deserialize<int[]>(m.GetProperty("clip"));
        start=JsonSerializer.Deserialize<int[]>(m.GetProperty("startUs"));
        columns=m.GetProperty("columns").GetInt32();
        duration=m.GetProperty("durationUs").GetInt32();
        scale=m.GetProperty("dpr").GetSingle(); var v=JsonSerializer.Deserialize<int[]>(m.GetProperty("viewport"));
        if(Math.Abs(scale-requestedScale)>.001||v.Length!=2||Math.Round(v[0]*(double)scale)!=w||Math.Round(v[1]*(double)scale)!=h||p.Length!=4||(start.Length<2||start.Length>120)||columns<=0||duration<=0)
            throw new InvalidDataException("Unexpected QA title atlas manifest");
        fixedPhase=frame;
        if(frame>=start.Length)throw new ArgumentOutOfRangeException(nameof(frame));
        var t=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        if(!ImageConversion.LoadImage(t,File.ReadAllBytes(Path.Combine(root,"sweep-atlas.png")),true)||
            t.width!=m.GetProperty("width").GetInt32()||t.height!=m.GetProperty("height").GetInt32()){
            UnityEngine.Object.Destroy(t);throw new InvalidDataException("Failed to load authored title atlas");
        }
        t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;atlas=t;
    }
    internal void SetPhase(int phase){if(phase>=0 && phase<start.Length)fixedPhase=phase;}
    internal void Draw(Rect viewport) {
        int i=fixedPhase;
        int elapsedUs=(int)Math.Min(int.MaxValue,(Time.realtimeSinceStartup-began)*1000000d);
        if(i<0) {
            int elapsed=elapsedUs%duration;
            i=Array.BinarySearch(start,elapsed);
            if(i<0)i=Math.Max(0,(~i)-1);
        }
        int w=p[2]-p[0],h=p[3]-p[1];
        var r=new Rect(viewport.x+p[0]/scale,viewport.y+p[1]/scale,w/scale,h/scale);
        var uv=new Rect((i%columns)*w/(float)atlas.width,1-((i/columns+1)*h/(float)atlas.height),w/(float)atlas.width,h/(float)atlas.height);
        GUI.DrawTextureWithTexCoords(r,atlas,uv,true);
        if(tracePath!=null&&!traceWritten){
            if(i!=previousPhase){trace.Add(new[]{i,elapsedUs,Time.frameCount});previousPhase=i;}
            if(elapsedUs>=duration+180000){
                File.WriteAllText(Path.Combine(tracePath,"native-title-playback.json"),JsonSerializer.Serialize(new{duration,frameCount=start.Length,trace}));
                traceWritten=true;
            }
        }
    }
    public void Dispose()=>UnityEngine.Object.Destroy(atlas);
}
