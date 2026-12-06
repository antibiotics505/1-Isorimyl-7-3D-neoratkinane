
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using GameUi.Embedded;
using UnityEngine;

namespace RatkinSettingsEntryProof;

// A geometry revision owns one bounded generator; a resize invalidates it.
// Source terms come from the authored page and only the current geometry is decoded.
internal sealed class AutomaticPhotoCatalogBake {
    // All proof sessions share the one game UI thread. Cache one immutable source
    // revision only; transition scratch and texture ownership stay per window.
    sealed record ReadyPixels(string Plan,Dictionary<int,byte[]> Photos,byte[][] Masks);
    static ReadyPixels cached;
    string planKey;
    internal bool CacheHit {get;private set;}
    readonly HtmlEngine engine; readonly bool rawWire=Environment.GetEnvironmentVariable("RATKIN_AUTO_CATALOG_WIRE_QA")=="1";
    int[] clip, ids;
    byte[][] phases;
    double dpr;
    readonly Dictionary<int,byte[]> pictures=new();
    int w,h,index; long retryAt;
    bool workerMode=Environment.GetEnvironmentVariable("RATKIN_AUTO_CATALOG_WORKER_QA")=="1";
    internal int WorkerJobs {get;private set;}
    internal bool WorkerFallback {get;private set;}
    internal string Settings { get; private set; }
    internal double LongestStepMs {get;private set;}
    internal double LongestEvalMs {get;private set;}
    internal double LongestDecodeMs {get;private set;}
    internal string LongestItem {get;private set;}
    public AutomaticPhotoCatalogBake(HtmlEngine engine){this.engine=engine;}
    internal NativePhotoCatalogProof Step(bool hold){
        long started=Stopwatch.GetTimestamp(); if(started<retryAt)return null; string action="geometry";
        try{
            if(clip==null){
                string proposal=engine.Eval("JSON.stringify(window.__previewBake.makePlan())");
                if(proposal=="null")return null;
                using var m=JsonDocument.Parse(proposal);
                var p=m.RootElement;
                int[] c=p.GetProperty("clip").Deserialize<int[]>(),i=p.GetProperty("indices").Deserialize<int[]>();
                double s=p.GetProperty("dpr").GetDouble();
                int n=p.GetProperty("count").GetInt32();
                if(c is not {Length:4}||i==null||i.Length<2||i.Length>16||n<2||n>64||Math.Abs(s-engine.Scale)>.002)
                    throw new InvalidDataException("Unexpected authored preview plan");
                int cw=c[2]-c[0],ch=c[3]-c[1];
                if(cw<=0||ch<=0||c[0]<0||c[1]<0||c[2]>engine.Width||c[3]>engine.Height||(long)cw*ch*n>10000000)
                    throw new InvalidDataException("Unexpected authored preview bounds");
                if((long)cw*ch*(n+4*i.Length)>20_000_000)
                    throw new InvalidDataException("Computed preview exceeds memory budget");
                clip=c;ids=i;dpr=s;w=cw;h=ch;phases=new byte[n][];
                                Settings=JsonSerializer.Serialize(new{clip,indices=ids,count=n,dpr,hold});
                string raw(string key)=>p.GetProperty(key).GetRawText();
                // Absolute integer viewport translation doesn't change projected pixels.
                planKey=string.Join("|",raw("signature"),cw,ch,raw("dpr"),raw("affine"),raw("backing"),raw("local"),raw("indices"));
                if(cached?.Plan==planKey){
                    CacheHit=true;
                    return new NativePhotoCatalogProof(clip,(float)dpr,w,h,cached.Photos,cached.Masks,ids[0]);
                }
                cached=null; // Do not retain an unused previous geometry during a rebuild.
                return null;
            }
            bool photo=index<ids.Length;
            int item=photo?ids[index]:index-ids.Length;
            action=(photo?"photo:":"phase:")+item;
            long beforeEval=Stopwatch.GetTimestamp();
            string call=workerMode
                ?"window.__previewBake.workerData('"+(photo?"photo":"phase")+"',"+item+")"
                :"window.__previewBake."+(photo?"photograph":"phase")+"("+item+","+(rawWire?"true":"false")+")";
            string data=engine.Eval(call);
            if(workerMode){
                if(data=="pending")return null;
                if(data=="worker-failed"){
                    workerMode=false;WorkerFallback=true;
                    engine.Eval("window.__previewBake.cancelWorker();true");
                    return null;
                }
                if(data!="null")WorkerJobs++;
            }
            LongestEvalMs=Math.Max(LongestEvalMs,Stopwatch.GetElapsedTime(beforeEval).TotalMilliseconds);
            if(data=="null"){
                // Reflow, scroll, or image decode changed while this partial revision
                // was staged. Discard only the unpublished pixels; HTML stays visible.
                clip=null;ids=null;phases=null;index=0;Settings=null;pictures.Clear();
                retryAt=Stopwatch.GetTimestamp()+Stopwatch.Frequency/5;
                return null;
            }
            if(data.Length>6_000_000)throw new InvalidDataException("Photo exceeds decode budget");
            long beforeDecode=Stopwatch.GetTimestamp();
            if(rawWire&&!workerMode){
                var pixels=PhotoBakeWire.Decode(Convert.FromBase64String(data),w,h,photo?4:1);
                LongestDecodeMs=Math.Max(LongestDecodeMs,Stopwatch.GetElapsedTime(beforeDecode).TotalMilliseconds);
                if(photo)pictures.Add(item,pixels);
                else{
                    if(item==0)Array.Clear(pixels);
                    if(item==phases.Length-1)Array.Fill(pixels,(byte)255);
                    phases[item]=pixels;
                }
                return Finish(hold);
            }
            var color=NativePhotoCatalogProof.Decode(Convert.FromBase64String(data),out int pw,out int ph);
            LongestDecodeMs=Math.Max(LongestDecodeMs,Stopwatch.GetElapsedTime(beforeDecode).TotalMilliseconds);
            if(pw!=w||ph!=h)throw new InvalidDataException("Decoded dimensions differ");
            if(photo)pictures.Add(item,MemoryMarshal.AsBytes(color.AsSpan()).ToArray());
            else {
                var mask=phases[item]=new byte[w*h];
                if(item==phases.Length-1)Array.Fill(mask,(byte)255);
                else if(item>0)for(int i=0;i<mask.Length;i++)mask[i]=color[i].r;
            }
            return Finish(hold);
        }finally{
            double total=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if(total>LongestStepMs){LongestStepMs=total;LongestItem=action;}
        }
    }
    NativePhotoCatalogProof Finish(bool hold){
        if(++index!=ids.Length+phases.Length)return null;
        if(workerMode)engine.Eval("window.__previewBake.cancelWorker();true");
        cached=new ReadyPixels(planKey,pictures,phases);
        return new NativePhotoCatalogProof(clip,(float)dpr,w,h,pictures,phases,ids[0]);
    }
}
